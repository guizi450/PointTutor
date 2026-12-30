# 指尖课堂 · PointTutor

[English](README.md) | [简体中文](README.zh.md)

开源 Windows AI 学习与教学助手。将鼠标放到不懂的界面、代码、公式或文件上，用文字或语音提问，听 AI 像老师一样讲解。实时陪练模式提供一步一步的操作指导，由学习者亲自完成操作。

## 功能
- **指哪讲哪**：鼠标定位、局部截图、框选提问、OCR、文件解析与上下文追问。
- **实时陪练（开发版）**：输入学习目标，框选操作区域，按步骤讲解；用户点击「做好了」后检查当前画面并继续，不代替用户操作电脑。
- **自然语音**：本地 SenseVoice 语音识别，Qwen3-TTS 流式自然朗读，支持多音色、语速和音量；不可用时回退 Windows 系统语音。
- **个性化讲解**：自定义讲解结构、数学公式显示与语音解释、可调快捷键。
- **多模型**：支持本地 Qwen3-VL 4B，也可使用用户自行配置的 OpenAI、DeepSeek、豆包、混元、Claude 等 API；本地用量面板记录本客户端调用。

## 下载与语言
从 [Releases](https://github.com/guizi450/PointTutor/releases/latest) 下载轻量 Windows 安装包，不包含模型权重和重型 AI 推理环境。安装时可选简体中文或英文；GitHub 默认英文，Gitee 默认中文。安装后在「设置 → 语言 → 保存」中切换，程序将重启并记住选择。仅用自填 API 和 Windows 系统语音即可开始基本对话；点击「完成」会自动弹出模型下载指引，可复制实际路径、打开目录或访问下载链接。开始菜单可重新打开「模型下载指引」，另有「可选模型安装」工具。指引列出 SenseVoiceSmall（麦克风语音识别）、Qwen3-TTS 1.7B CustomVoice（自然朗读）和 Qwen3-VL 4B（本地看屏），按需选择，只有主动选择下载才会下载模型。Windows 系统语音需要对应语言包。

## 快速开始

### 1. 环境准备
- **直接安装 / 基础 API 模式**：Windows 10/11 64 位、.NET Framework 4.8、网络、自备 API Key；系统语音需对应 Windows 语言包。不需要 Python、开发 SDK 或独立显卡。内存建议 8GB，16GB 更舒适。
- **从源码编译**：.NET SDK、.NET Framework 4.8 Developer Pack、Windows SDK、PowerShell 7。
- **可选本地模型**：模型安装脚本需要 Python 3.13，本地 Qwen 看屏及自然朗读需兼容 NVIDIA 显卡及运行库。

### 2. 编译
在 PowerShell 7 中执行：

~~~powershell
git clone https://github.com/guizi450/PointTutor.git
cd PointTutor
.\build.ps1
~~~

构建脚本会准备固定版本的数学排版依赖及 Windows Runtime 引用。成功后双击根目录 `PointTutor.exe`。源码仓库不包含 EXE、模型权重、字体或大型运行库。

### 3. 模型配置
- **API 模式**：切换所需云端通道 → 偏好设置 → 接入详情，填写自己的 API Key 和模型 ID，确认并保存。可在设置中清除密钥；调用费用由所选供应商决定。
- **本地看屏**：执行 `python scripts/setup/setup_local.py` 下载并校验 Qwen3-VL 4B 和 llama.cpp；或把主模型与视觉编码器放入 `runtime/models/vision`，准备 llama-server.exe 及运行库。模型文件是 [Qwen3VL-4B-Instruct-Q4_K_M.gguf](https://modelscope.cn/models/Qwen/Qwen3-VL-4B-Instruct-GGUF) 及 `mmproj-Qwen3VL-4B-Instruct-Q8_0.gguf`。可用 `POINTTUTOR_LLAMA_SERVER` 指定现有 llama-server.exe。
- **本地语音识别**：安装 NumPy，再执行 `python scripts/setup/setup_voice.py`。若 Python 不在 PATH，设置 `POINTTUTOR_PYTHON` 为解释器完整路径。
- **自然朗读（可选）**：创建 `.qwen-fast-env` 虚拟环境，配置兼容 PyTorch CUDA、faster-qwen3-tts（此前验证版本 0.5.4），下载 [Qwen3-TTS 1.7B CustomVoice](https://huggingface.co/Qwen/Qwen3-TTS-12Hz-1.7B-CustomVoice) 至 `runtime/models/qwen-tts`，或设置 `POINTTUTOR_QWEN_TTS_DIR`。模型不可用时回退系统朗读。

## 基本操作

| 快捷键 | 功能 |
|---|---|
| Ctrl + Alt + A | 指向目标并语音提问 |
| Ctrl + Alt + R | 框选区域并提问 |
| Ctrl + Alt + E | 解释公式 |
| Ctrl + Alt + S | 沿用当前目标追问 |
| Alt + F | 实时陪练目标弹窗内语音输入 |

快捷键均可在偏好设置修改。实时陪练：输入目标 → 框选 → 按语音指引操作 → 点击「做好了」→ 验证下一步。遇到界面变化可重新框选。

## 隐私与安全
GitHub 渠道安装包提供可选的匿名使用统计。首次交互安装默认勾选，可在安装前取消，也可在偏好设置中关闭或删除数据。统计包含渠道、随机编号、时间、版本、功能类别、耗时和错误分类，不包含截图、语音、文件、问答内容或硬件标识。静默新装、普通源码构建和预览构建不上报。用户自行选择的模型 API 会在启用时接收提问、相关上下文和所选图片；可能计费。录音转写及语音朗读在本地完成。API 密钥通过当前 Windows 用户的 DPAPI 加密保存。使用截图前请避开密码和敏感窗口；AI 讲解可能有误，需要核对实际界面。

## 构建安装包
安装 Inno Setup 6.5 或以上版本，运行 `.\installer\build-installers.ps1`，两种默认语言的安装包会生成于 `artifacts/releases`。开源版配置目录独立为 `%LOCALAPPDATA%\PointTutor.OpenSource`，卸载保留用户自行下载的模型和个人设置。

## 开发
详见 [项目结构](docs/PROJECT-STRUCTURE.md)。执行 `.\build.ps1 -Tests` 构建回归测试程序，部分测试需要本地模型或图形/语音环境。运行时与构建产物均由本机生成。

## 许可证
本项目源代码采用 [GPL-3.0](LICENSE)。第三方模型、语音引擎、数学排版库及字体遵循各自许可证，详见 [第三方许可](docs/licenses/THIRD-PARTY.md)。

作者：guizi450
