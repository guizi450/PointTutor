# PointTutor · Windows AI Learning Assistant

[English](README.md) | [简体中文](README.zh.md)

An open-source desktop learning companion for Windows. Point at an unfamiliar interface, code snippet, equation, or file, ask a question in text or voice, and receive a spoken explanation. The interactive coaching mode guides you through a task step by step while you perform the actions yourself.

## Features
- **Point and ask:** cursor targeting, region capture, OCR, document parsing and contextual follow-up questions.
- **Interactive coaching (development version):** set a goal, select a screen region, follow spoken instructions, then click Done to verify the next step. It does not operate the computer on the learner's behalf.
- **Local speech:** SenseVoice recognition, Qwen3-TTS streaming narration, multiple voices and adjustable speech speed; falls back to Windows speech when unavailable.
- **Custom teaching:** editable explanation templates, mathematical rendering, formula narration and configurable shortcuts.
- **Multiple models:** local Qwen3-VL 4B or user-configured model APIs such as OpenAI, DeepSeek, Doubao, Hunyuan and Claude. The local usage panel shows requests made by this client.

## Downloads
Download the lightweight Windows installer from [Releases](https://github.com/guizi450/PointTutor/releases/latest). No model weights or heavy AI runtime are bundled. Select English or Simplified Chinese in the installer; GitHub defaults to English and Gitee defaults to Chinese. After installation use Settings → Language → Save to restart in the selected language. Use your own API with Windows speech for immediate basic use. Click **Finish** to see download links and copy or open your actual model folders. Reopen the guide from Start → Model download guide. Start → Optional Model Setup provides installation scripts. The guide lists SenseVoiceSmall for microphone recognition, Qwen3-TTS 1.7B CustomVoice for natural narration, and Qwen3-VL 4B for local screen understanding. Model downloads begin only when you choose a setup option. Windows speech requires the matching Windows language pack.

## Getting started

### 1. Requirements
- **Prebuilt installer / basic API mode:** Windows 10/11 x64, .NET Framework 4.8, internet connection, your API key and matching Windows language pack for system speech. No Python, developer SDK or GPU required. 8 GB RAM is a suggested starting point; 16 GB is preferable.
- **Build from source:** .NET SDK, .NET Framework 4.8 Developer Pack, Windows SDK and PowerShell 7.
- **Optional local models:** Python 3.13 for the local setup scripts; local Qwen vision and natural narration require a compatible NVIDIA GPU/runtime.

### 2. Build
In PowerShell 7:

~~~powershell
git clone https://github.com/guizi450/PointTutor.git
cd PointTutor
.\build.ps1
~~~

The build prepares pinned math-rendering dependencies and Windows Runtime references. Launch the generated `PointTutor.exe` in the repository root. Executables, model weights, fonts and large runtimes are not included in this source repository.

### 3. Configure models
- **API mode:** select a provider → Preferences → Connection details. Enter your own API key and model ID, confirm and save. API charges depend on your chosen provider.
- **Local visual model:** run `python scripts/setup/setup_local.py` to download and verify Qwen3-VL 4B and llama.cpp. Alternatively, place the [Qwen3VL-4B-Instruct-Q4_K_M.gguf](https://huggingface.co/Qwen/Qwen3-VL-4B-Instruct-GGUF) and `mmproj-Qwen3VL-4B-Instruct-Q8_0.gguf` files in `runtime/models/vision` and prepare llama-server.exe and its dependencies. Set `POINTTUTOR_LLAMA_SERVER` to use an existing server executable.
- **Local speech recognition:** install NumPy, then run `python scripts/setup/setup_voice.py`. If Python is not on PATH, set `POINTTUTOR_PYTHON` to its full executable path.
- **Optional natural narration:** create the `.qwen-fast-env` virtual environment, install compatible CUDA PyTorch and faster-qwen3-tts (previously tested with version 0.5.4), via the virtual environment, and download [Qwen3-TTS 1.7B CustomVoice](https://huggingface.co/Qwen/Qwen3-TTS-12Hz-1.7B-CustomVoice) into `runtime/models/qwen-tts`, or set `POINTTUTOR_QWEN_TTS_DIR`. Windows speech is the fallback.

## Usage

| Shortcut | Action |
|---|---|
| Ctrl + Alt + A | Point and ask by voice |
| Ctrl + Alt + R | Select a region and ask |
| Ctrl + Alt + E | Explain a mathematical formula |
| Ctrl + Alt + S | Follow up on the current target |
| Alt + F | Voice input in the coaching goal dialog |

Shortcuts are configurable in Preferences. For coaching: enter a goal → select the region → follow the instruction → click Done → verify the next step. Re-select the region if the UI changes.

## Privacy and safety
The GitHub installer offers optional anonymous usage statistics. The initial interactive setup box is checked by default. Uncheck it before installing, or disable analytics and request deletion in Settings. Reports include the edition, random identifiers, version, timestamps, feature categories, durations and error categories. They exclude screen images, recordings, files, conversations and hardware identifiers. Fresh silent installs, default source builds and review builds send no reports. If you select a cloud model API, your question, relevant context and selected images may be sent to that provider and incur charges. Speech recognition and narration run locally. API keys are protected with Windows DPAPI under the current account. Avoid capturing passwords or sensitive windows; verify AI explanations against the actual interface.

## Build an installer
Install Inno Setup 6.5 or newer, then run `.\installer\build-installers.ps1`. This builds both default-language installers under `artifacts/releases`. The open-source settings directory is `%LOCALAPPDATA%\PointTutor.OpenSource`; original installations are separate. User-downloaded models and settings are retained on uninstall.

## Development
See [project structure](docs/PROJECT-STRUCTURE.md). Run `.\build.ps1 -Tests` to compile the regression tests. Some tests require local models or a graphical/audio environment. Runtime dependencies and build outputs are generated locally.

## License
Project source code is licensed under [GPL-3.0](LICENSE). Third-party models, engines, libraries and fonts retain their own licenses; see [third-party notices](docs/licenses/THIRD-PARTY.md).

Author: guizi450
