# PureType

A lightweight Windows desktop app that turns your voice into keystrokes — in real time. Speak into your microphone and the recognized text is typed directly into whichever window has focus.

Built with WPF (.NET 8). Supports two transcription engines: [Deepgram](https://deepgram.com/) Nova-2 (cloud, via WebSocket) and [Whisper.net](https://github.com/sandrohanea/whisper.net) (local, offline, with optional CUDA GPU acceleration).

![Windows](https://img.shields.io/badge/platform-Windows-blue)
![.NET 8](https://img.shields.io/badge/.NET-8.0-purple)
![License](https://img.shields.io/badge/license-MIT-green)

---

<p align="center">
  <img src="docs/screenshot.png" alt="PureType screenshot" width="350">
</p>

## Features

- **Dual transcription engines**
  - **Deepgram** (cloud) — Real-time streaming via WebSocket with Nova-3 model, interim results with live preview, automatic reconnect with exponential backoff
  - **Whisper** (local) — Offline transcription using [Whisper.net](https://github.com/sandrohanea/whisper.net) with GGML models, optional CUDA GPU acceleration
- **Types into any window** — Recognized text is injected as simulated keystrokes (Unicode `SendInput`), working in editors, browsers, chat apps, and terminals
- **Three input modes** — *Type* (simulated keystrokes; text of 50 characters or more is pasted and your clipboard restored 3 seconds later), *Paste* (clipboard + Ctrl+V, avoids Windows 11 text suggestion popups), or *Copy* (clipboard only for manual pasting)
- **Terminal-aware** — Automatically detects terminal windows (Windows Terminal, PowerShell, cmd, Warp, Alacritty, etc.) and uses clipboard paste instead of `SendInput`
- **Configurable input delay** — Optional per-character delay for apps that drop fast simulated keystrokes
- **Two input modes** (always active simultaneously)
  - **Toggle** — Press a hotkey to start/stop recording
  - **Push-to-Talk** — Hold a key to record, release to stop
- **AI post-processing** — Optionally send transcribed text through an LLM (OpenAI, Anthropic, OpenRouter, Google Gemini) for cleanup, formatting, or transformation
- **Floating status overlay** — Always-on-top pill showing recording state, draggable to any position (double-click to reset, middle-click to hide). Essential for multi-window workflows
- **Auto-capitalization** — Automatically capitalizes the first letter after sentence-ending punctuation (`.` `?` `!`) and newlines
- **Code formatter voice commands** — Say "camel case foo bar" to get `fooBar`, "snake case" for `foo_bar`, "kebab case" for `foo-bar`, "pascal case" for `FooBar`, plus "upper case", "lower case", and "no space". Say "stop" to end formatting and continue with normal text
- **Language quick-switch** — Cycle between German, English, and Automatic with a configurable hotkey. Whisper switches instantly; Deepgram reconnects automatically. Also available as a combo box in the main window
- **Usage statistics** — Track words dictated, sessions, and recording duration (today and all-time) with a 30-day history chart. Stats shown in the main window footer and in a dedicated Statistics window
- **Voice activity detection (VAD)** — Automatically stops recording after silence
- **Text replacements** — Define custom text substitutions applied to transcribed text
- **Copy a dictation** — Copy button at the end of each dictation in the transcript panel; copies the AI-processed text if there is one
- **Transcript export** — Export the current session transcript as a timestamped `.txt` file
- **Configurable shortcuts** — Assign any key or key combination (including Win+key chords) for toggle and PTT
- **Microphone selection** — Choose from available input devices with a live VU meter
- **Keyword boosting** — Improve recognition accuracy for domain-specific terms (both engines, see [Keyword Boosting](#keyword-boosting))
- **Multi-language** — Supports German, English, and automatic language detection
- **Audio feedback** — Choose from 5 signal tone presets (or silence) for recording start/stop
- **System tray** — Minimizes to tray with dynamic status icon, toast notifications for recording and connection state
- **Start minimized** — Optional launch directly to system tray
- **Auto-connect** — Connects automatically on startup if an API key is saved
- **Auto-reconnect** — Deepgram connections are automatically restored with exponential backoff (up to 10 attempts) and toast notifications
- **Settings dialog** — All configuration in one place, including provider selection, shortcuts, audio, and AI settings
- **Themes** — Dark (Catppuccin Mocha) and Light (Catppuccin Latte) color palettes with Auto mode that follows the Windows system setting
- **Mute function** — Mute/unmute the microphone with a configurable shortcut; muted state shown in status bar and tray menu
- **Input mode selection** — Choose between *Type* (SendInput), *Paste* (clipboard + auto Ctrl+V), or *Copy* (clipboard only) in Settings
- **First-run wizard** — On first launch, a guided setup wizard helps select a transcription provider and enter API credentials
- **Audio device hot-swap** — Detects when microphones are connected or disconnected and refreshes the device list automatically
- **Transcript search** — Search through saved transcript sessions by keyword with real-time filtering and text highlighting
- **Auto-update check** — Silently checks GitHub Releases on startup and offers a manual check in the About dialog
- **Configurable log level** — Set log verbosity (Debug / Information / Warning) from Settings, applied at runtime

## Important Notes

> **Local Whisper mode** works on CPU out of the box. For faster inference, an NVIDIA GPU with [CUDA drivers](https://www.nvidia.com/drivers) is recommended — the app automatically uses GPU acceleration when available.

> **Deepgram (cloud mode)** requires a [Deepgram account](https://console.deepgram.com/). A free tier is available, but usage beyond the free quota will incur costs. See [Deepgram pricing](https://deepgram.com/pricing) for details.

> **Terminal windows and clipboard:** When the focused window is a terminal (Windows Terminal, PowerShell, cmd, Warp, Alacritty, etc.), PureType automatically uses clipboard paste (Ctrl+V) instead of simulated keystrokes, because terminals do not reliably accept `SendInput`. This happens regardless of the input mode setting. The *Paste* and *Copy* modes will also overwrite your current clipboard contents.
>
> **Windows 11 text suggestion popup:** If you see a floating white panel near the cursor while dictating, switch to *Paste* input mode in Settings. The default *Type* mode uses `SendInput` which can trigger the Windows 11 text prediction UI in some editors.

## Prerequisites

- **Windows 10/11**
- [**.NET 8 SDK**](https://dotnet.microsoft.com/download/dotnet/8.0) or later
- **For Whisper (local):** NVIDIA GPU with CUDA drivers (optional, for faster inference)
- **For Deepgram (cloud):** A [Deepgram API key](https://console.deepgram.com/) (free tier available, pay-as-you-go beyond that)
- Whisper GGML models are downloaded automatically on first use (~150 MB–1.5 GB depending on model size)

## Download

Grab the latest portable ZIP from the [Releases page](https://github.com/jadirc/PureType/releases). It is fully self-contained — no .NET runtime install needed. Just extract and run.

## Getting Started

```bash
git clone https://github.com/jadirc/PureType.git
cd PureType
dotnet run
```

On first launch, a setup wizard guides you through selecting a transcription provider and entering your credentials. You can also configure everything later via the Settings dialog (gear icon).

## Usage

| Action | Default Shortcut |
|---|---|
| Start/stop recording (toggle mode) | `Ctrl+Alt+X` |
| Record while held (push-to-talk mode) | `Win+L-Ctrl` |
| Mute/unmute microphone | *(not set)* |
| Cycle language (DE → EN → Auto) | *(not set)* |

Both input modes are always active simultaneously. Mute and language switch shortcuts can be assigned in Settings.

1. **Connect** — Enter your API key in Settings and click *Connect*
2. **Speak** — Press your hotkey and start talking. The transcript appears in the preview panel and is simultaneously typed into the focused window.
3. **Customize shortcuts** — Open Settings and click the shortcut field to record a new key combination
4. **Export transcript** — Click *Export* in the transcript panel or use the tray menu to save the session as a timestamped `.txt` file

### Code Formatter Voice Commands

While dictating, say a format command followed by the words to format:

| Voice Command | Output |
|---|---|
| "camel case foo bar" | `fooBar` |
| "snake case foo bar" | `foo_bar` |
| "kebab case foo bar" | `foo-bar` |
| "pascal case foo bar" | `FooBar` |
| "upper case foo bar" | `FOO BAR` |
| "lower case foo bar" | `foo bar` |
| "no space foo bar" | `foobar` |

Say **"stop"** after the words to end formatting and continue with normal text: "camel case my variable stop is assigned here" → `myVariable is assigned here`.

Settings are persisted automatically to `%LOCALAPPDATA%\PureType\settings.json`.

### Keyword Boosting

Both transcription engines support keyword boosting to improve recognition of technical terms, proper names, or domain-specific vocabulary. Enter comma-separated terms in the **KEYWORDS (Boost)** field in Settings.

**How it works per engine:**

| | Deepgram (cloud) | Whisper (local) |
|---|---|---|
| **Mechanism** | `keywords` URL parameter with intensifier `:5` | Initial prompt (`WithPrompt`) conditioning the decoder |
| **Effect** | API boosts probability of matching these terms during decoding | Terms are prepended as context, biasing the model toward this vocabulary |
| **Strength** | Strong — intensifier value of 5 on a scale of -10 to 10 | Depends on model size (see below) |

**Example:** Entering `Claude, PureType, CUDA, NAudio` in the keywords field will:
- **Deepgram:** Append `&keywords=Claude:5&keywords=PureType:5&keywords=CUDA:5&keywords=NAudio:5` to the WebSocket URL
- **Whisper:** Set the initial prompt to `"Terms: Claude, PureType, CUDA, NAudio."`

**Whisper model size matters for keywords:**

| Model | Parameters | Keyword effectiveness |
|---|---|---|
| tiny | 39M | Weak — limited capacity to leverage prompt context |
| base | 74M | Weak to moderate |
| small | 244M | Moderate — noticeable improvement |
| medium | 769M | Good — recommended for serious keyword boosting |
| large | 1.55B | Best — fully leverages prompt context |

> **Tip:** Keep the keyword list focused on terms that are actually misrecognized. Adding too many generic words dilutes the effect. Whisper's prompt is limited to ~224 tokens (~800 characters) — put the most important terms first.

## Architecture

```
PureType/
├── MainWindow.xaml(.cs)              # UI & orchestration
├── SettingsWindow.xaml(.cs)          # Settings dialog
├── AboutWindow.xaml(.cs)             # About dialog with OSS credits
├── ToastWindow.xaml(.cs)             # Non-intrusive status notifications
├── LogWindow.xaml(.cs)               # Debug log viewer
├── TrayMenuWindow.xaml(.cs)          # Themed tray context menu
├── WelcomeWindow.xaml(.cs)           # First-run setup wizard
├── TranscriptHistoryWindow.xaml(.cs) # Transcript history with search
├── StatsWindow.xaml(.cs)            # Usage statistics (today/all-time/30-day history)
├── StatusOverlayWindow.xaml(.cs)    # Floating always-on-top status pill
├── Services/
│   ├── ITranscriptionProvider.cs     # Common interface for transcription engines
│   ├── DeepgramService.cs            # WebSocket streaming to Deepgram Nova-3 (auto-reconnect)
│   ├── WhisperService.cs             # Local offline transcription via Whisper.net
│   ├── WhisperModelManager.cs        # GGML model downloading & caching
│   ├── AudioCaptureService.cs        # Microphone capture (NAudio, 16kHz/16bit/mono)
│   ├── RecordingController.cs        # Recording lifecycle, audio routing, VAD, transcript collection
│   ├── VadService.cs                 # Voice activity detection (auto-stop on silence)
│   ├── KeyboardInjector.cs           # Win32 SendInput / clipboard paste (configurable delay)
│   ├── ReplacementService.cs         # User-defined text substitutions
│   ├── SettingsService.cs            # JSON settings persistence & migration
│   ├── StatsService.cs              # Usage statistics tracking & daily persistence
│   ├── CodeFormatter.cs             # Voice-triggered code formatting commands
│   ├── SoundFeedback.cs              # Synthesized WAV tone presets
│   ├── UpdateChecker.cs              # GitHub release update checking
│   └── LogWindowSink.cs              # Serilog sink for the log viewer
├── Helpers/
│   ├── KeyboardHookService.cs        # Low-level keyboard hook (WH_KEYBOARD_LL)
│   ├── TrayIconManager.cs            # System tray icon with dynamic status dot
│   ├── ThemeManager.cs               # Theme switching with dissolve animation
│   └── UiHelper.cs                   # Shared UI helper methods
├── Themes/
│   ├── Dark.xaml                     # Catppuccin Mocha color palette
│   └── Light.xaml                    # Catppuccin Latte color palette
└── Resources/
    └── mic.ico                       # Application icon
```

The app follows a simple code-behind architecture — no DI container or MVVM framework. `MainWindow` is the central orchestrator that wires together the services and manages state. `RecordingController` and `TrayIconManager` are extracted from MainWindow to keep it focused on UI orchestration.

### Data Flow

```
                                                    ┌─ DeepgramService (WebSocket, cloud)
Microphone → AudioCaptureService → RecordingController ─┤                                      → transcript
                                                    └─ WhisperService (local, offline)            ↓
                                                          AutoCapitalize → CodeFormatter → ReplacementService → KeyboardInjector → active window
```

## Dependencies

| Package | Purpose |
|---|---|
| [NAudio](https://github.com/naudio/NAudio) 2.2.1 | Audio capture |
| [Whisper.net](https://github.com/sandrohanea/whisper.net) 1.9.0 | Local Whisper transcription |
| Whisper.net.Runtime 1.9.0 | Whisper native runtime (CPU) |
| Whisper.net.Runtime.Cuda.Windows 1.9.0 | Whisper CUDA GPU acceleration |
| [Serilog](https://serilog.net/) 4.2.0 | Structured logging |
| Serilog.Sinks.File 6.0.0 | File log output |

## Building

```bash
dotnet build
```

The project targets `net8.0-windows` and requires `UseWPF` and `UseWindowsForms` (for the tray icon). `AllowUnsafeBlocks` is enabled for Win32 interop structs.

## Logging

Logs are written to `%LOCALAPPDATA%\PureType\log.txt` (rolling daily, 7-day retention). A built-in log viewer is accessible via the **Log** button in the transcript panel.

## Contributing

Contributions are welcome! Feel free to open issues or submit pull requests.

1. Fork the repository
2. Create a feature branch (`git checkout -b feature/my-feature`)
3. Commit your changes
4. Push to the branch and open a Pull Request

## License

This project is licensed under the MIT License — see the [LICENSE](LICENSE) file for details.

## Acknowledgments

- [Deepgram](https://deepgram.com/) for the real-time cloud speech recognition API
- [Whisper.net](https://github.com/sandrohanea/whisper.net) for local offline transcription
- [NAudio](https://github.com/naudio/NAudio) for .NET audio capture
- UI themes inspired by [Catppuccin](https://github.com/catppuccin/catppuccin) (Mocha & Latte palettes)
