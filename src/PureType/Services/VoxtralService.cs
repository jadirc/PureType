using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using Serilog;

namespace PureType.Services;

public class VoxtralService : ITranscriptionProvider
{
    private readonly string _apiKey;
    private readonly string _model;
    private string _language;
    private readonly HttpClient _http = new();
    private readonly MemoryStream _audioBuffer = new();
    private readonly object _bufferLock = new();
    private bool _connected;

    public event Action<string, bool>? TranscriptReceived;
    public event Action<string>? ErrorOccurred;
    public event Action? Disconnected;
    public event Action? SilenceSkipped;
    public event Action<TimeSpan>? TranscriptionTimed;

    public bool IsConnected => _connected;

    private readonly string[] _contextBias;

    // Per-chunk (100ms) RMS that counts as speech. Sits close to the noise floor instead
    // of just below normal speech level, so that a lower microphone gain doesn't get
    // real dictation rejected as silence.
    private const float SpeechRmsThreshold = 0.01f;

    public VoxtralService(string apiKey, string model, string language = "de", string? keywords = null)
    {
        _apiKey = apiKey;
        _model = model;
        _language = string.IsNullOrEmpty(language) ? "auto" : language;
        _contextBias = ParseKeywords(keywords);
    }

    /// <summary>
    /// Splits the comma-separated keywords setting into context_bias terms.
    /// Terms containing whitespace are dropped: Mistral rejects them (error 3051)
    /// and fails the whole request with HTTP 400. Multi-word entries such as
    /// "Isel (not EaseL)" are meant for the Whisper prompt, not this API.
    /// </summary>
    internal static string[] ParseKeywords(string? keywords)
    {
        var terms = (keywords ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .ToArray();

        var dropped = terms.Where(t => t.Any(char.IsWhiteSpace)).ToArray();
        if (dropped.Length > 0)
            Log.Warning("Voxtral: dropping context_bias terms with whitespace (API rejects them): {Terms}",
                string.Join(" | ", dropped));

        return terms.Except(dropped).ToArray();
    }

    public Task ConnectAsync()
    {
        _connected = true;
        Log.Information("VoxtralService ready: Model={Model}, Language={Language}", _model, _language);
        return Task.CompletedTask;
    }

    public Task SendAudioAsync(byte[] audioData)
    {
        if (!_connected) return Task.CompletedTask;
        lock (_bufferLock)
        {
            _audioBuffer.Write(audioData, 0, audioData.Length);
        }
        return Task.CompletedTask;
    }

    public async Task SendFinalizeAsync()
    {
        if (!_connected) return;

        byte[] pcmData;
        lock (_bufferLock)
        {
            pcmData = _audioBuffer.ToArray();
            _audioBuffer.SetLength(0);
        }

        if (pcmData.Length < 3200) // less than 100ms
            return;

        var originalBytes = pcmData.Length;
        pcmData = CompressSilence(pcmData);
        if (pcmData.Length < originalBytes)
        {
            Log.Debug("Voxtral: compressed silence {OriginalSeconds:F1}s → {CompressedSeconds:F1}s",
                originalBytes / 2.0 / 16000, pcmData.Length / 2.0 / 16000);
        }

        Log.Debug("Voxtral: processing {Bytes} bytes ({Seconds:F1}s) of audio",
            pcmData.Length, pcmData.Length / 2.0 / 16000);

        var (peak, rms) = ComputeLevels(pcmData);
        Log.Debug("Voxtral audio stats: peak={Peak:F4}, rms={Rms:F4}", peak, rms);

        if (!HasSpeech(pcmData))
        {
            Log.Debug("Voxtral: skipping likely silence (peak={Peak:F4}, rms={Rms:F4}, threshold={Threshold:F4})",
                peak, rms, SpeechRmsThreshold);
            SilenceSkipped?.Invoke();
            return;
        }

        var wav = BuildWav(pcmData);

        try
        {
            var sw = Stopwatch.StartNew();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));

            using var content = new MultipartFormDataContent();
            var fileContent = new ByteArrayContent(wav);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
            content.Add(fileContent, "file", "audio.wav");
            content.Add(new StringContent(_model), "model");
            if (_language != "auto")
                content.Add(new StringContent(_language), "language");
            foreach (var term in _contextBias)
                content.Add(new StringContent(term), "context_bias");

            using var request = new HttpRequestMessage(HttpMethod.Post,
                "https://api.mistral.ai/v1/audio/transcriptions");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
            request.Content = content;

            var response = await _http.SendAsync(request, cts.Token);
            var json = await response.Content.ReadAsStringAsync(cts.Token);
            sw.Stop();

            if (!response.IsSuccessStatusCode)
            {
                var msg = $"Voxtral API error {(int)response.StatusCode}: {json}";
                Log.Error(msg);
                ErrorOccurred?.Invoke(msg);
                return;
            }

            var text = ParseTranscript(json);
            Log.Debug("Voxtral result ({Elapsed}ms): \"{Text}\"", sw.ElapsedMilliseconds, text);
            TranscriptionTimed?.Invoke(sw.Elapsed);

            if (!string.IsNullOrWhiteSpace(text))
                TranscriptReceived?.Invoke(text.Trim(), true);
            else
                Log.Warning("Voxtral returned empty transcript for {Bytes} bytes of audio", pcmData.Length);
        }
        catch (OperationCanceledException)
        {
            Log.Warning("Voxtral transcription timed out after 30s");
            ErrorOccurred?.Invoke("Voxtral timed out — try again");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Voxtral transcription failed");
            ErrorOccurred?.Invoke($"Voxtral error: {ex.Message}");
        }
    }

    public Task SetLanguageAsync(string language)
    {
        _language = string.IsNullOrEmpty(language) ? "auto" : language;
        Log.Information("Voxtral language changed to {Language}", _language);
        return Task.CompletedTask;
    }

    internal static string ParseTranscript(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("text").GetString() ?? "";
    }

    internal static byte[] BuildWav(byte[] pcmData)
    {
        var wav = new byte[44 + pcmData.Length];
        var ms = new MemoryStream(wav);
        using var bw = new BinaryWriter(ms);

        // RIFF header
        bw.Write("RIFF"u8);
        bw.Write(36 + pcmData.Length);     // file size - 8
        bw.Write("WAVE"u8);

        // fmt chunk
        bw.Write("fmt "u8);
        bw.Write(16);                      // chunk size
        bw.Write((short)1);                // audio format: PCM
        bw.Write((short)1);                // channels: mono
        bw.Write(16000);                   // sample rate
        bw.Write(16000 * 1 * 16 / 8);     // byte rate
        bw.Write((short)(1 * 16 / 8));    // block align
        bw.Write((short)16);              // bits per sample

        // data chunk
        bw.Write("data"u8);
        bw.Write(pcmData.Length);
        bw.Write(pcmData);

        return wav;
    }

    internal static (float peak, float rms) ComputeLevels(byte[] pcmData)
    {
        int sampleCount = pcmData.Length / 2;
        if (sampleCount == 0) return (0f, 0f);

        float peak = 0f;
        float sumSq = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            short s = (short)(pcmData[i * 2] | (pcmData[i * 2 + 1] << 8));
            float sample = s / 32768f;
            float abs = Math.Abs(sample);
            if (abs > peak) peak = abs;
            sumSq += sample * sample;
        }
        return (peak, (float)Math.Sqrt(sumSq / sampleCount));
    }

    /// <summary>
    /// Shortens runs of silence longer than <paramref name="minSilenceForCompressionMs"/>
    /// down to <paramref name="paddingMs"/> next to each adjoining speech segment.
    /// Whisper-based models (incl. Voxtral) tend to emit the end-of-transcript token early
    /// when they encounter long silences, dropping anything spoken after a pause.
    /// Compressing silence keeps both segments
    /// in the same decoding pass. The padding sits on both sides because soft word onsets
    /// and endings (s, f, h) fall below the threshold and would otherwise be cut off.
    /// </summary>
    internal static byte[] CompressSilence(
        byte[] pcmData,
        float silenceRmsThreshold = 0.01f,
        int paddingMs = 300,
        int minSilenceForCompressionMs = 1000)
    {
        const int sampleRate = 16000;
        const int chunkMs = 100;
        const int chunkSamples = sampleRate * chunkMs / 1000; // 1600
        const int chunkBytes = chunkSamples * 2;              // 3200

        int chunkCount = pcmData.Length / chunkBytes;
        if (chunkCount == 0) return pcmData;

        var isSilent = new bool[chunkCount];
        for (int c = 0; c < chunkCount; c++)
        {
            float sumSq = 0;
            int start = c * chunkSamples;
            int end = start + chunkSamples;
            for (int k = start; k < end; k++)
            {
                short s = (short)(pcmData[k * 2] | (pcmData[k * 2 + 1] << 8));
                float sample = s / 32768f;
                sumSq += sample * sample;
            }
            float rms = (float)Math.Sqrt(sumSq / chunkSamples);
            isSilent[c] = rms < silenceRmsThreshold;
        }

        int paddingChunks = paddingMs / chunkMs;
        int minCompressChunks = minSilenceForCompressionMs / chunkMs;

        using var ms = new MemoryStream(pcmData.Length);
        int i = 0;
        while (i < chunkCount)
        {
            if (!isSilent[i])
            {
                ms.Write(pcmData, i * chunkBytes, chunkBytes);
                i++;
            }
            else
            {
                int runStart = i;
                while (i < chunkCount && isSilent[i]) i++;
                int runLength = i - runStart;
                // Leading silence has no word before it, trailing silence none after it
                int keepAfterSpeech = runStart > 0 ? paddingChunks : 0;
                int keepBeforeSpeech = i < chunkCount ? paddingChunks : 0;

                if (runLength < minCompressChunks || runLength <= keepAfterSpeech + keepBeforeSpeech)
                {
                    ms.Write(pcmData, runStart * chunkBytes, runLength * chunkBytes);
                }
                else
                {
                    ms.Write(pcmData, runStart * chunkBytes, keepAfterSpeech * chunkBytes);
                    ms.Write(pcmData, (i - keepBeforeSpeech) * chunkBytes, keepBeforeSpeech * chunkBytes);
                }
            }
        }

        // Preserve any trailing partial chunk verbatim (never compress what we can't classify)
        int processedBytes = chunkCount * chunkBytes;
        if (pcmData.Length > processedBytes)
            ms.Write(pcmData, processedBytes, pcmData.Length - processedBytes);

        return ms.ToArray();
    }

    internal static bool HasSpeech(byte[] pcmData)
    {
        const int chunkSamples = 1600; // 100ms at 16kHz
        const int minSpeechChunks = 2;

        int sampleCount = pcmData.Length / 2;
        int speechChunkCount = 0;

        for (int offset = 0; offset < sampleCount; offset += chunkSamples)
        {
            int end = Math.Min(offset + chunkSamples, sampleCount);
            float chunkSumSq = 0;
            for (int k = offset; k < end; k++)
            {
                short s = (short)(pcmData[k * 2] | (pcmData[k * 2 + 1] << 8));
                float sample = s / 32768f;
                chunkSumSq += sample * sample;
            }
            float chunkRms = (float)Math.Sqrt(chunkSumSq / (end - offset));
            if (chunkRms >= SpeechRmsThreshold)
                speechChunkCount++;
            if (speechChunkCount >= minSpeechChunks)
                return true;
        }

        return false;
    }

    public ValueTask DisposeAsync()
    {
        _connected = false;
        _http.Dispose();
        _audioBuffer.Dispose();
        Disconnected?.Invoke();
        return ValueTask.CompletedTask;
    }
}
