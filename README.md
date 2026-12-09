# mashu_android

面向 2026 ROBOCON 仿生足式机器人任务赛开发的 Unity Android 视觉与通信项目。应用通过手机摄像头识别四则运算题，计算答案并对 4 取模，将得到的 0–3 号高分归位区编号发送给机器人控制端。

## 主要功能

- Android 摄像头采集、画面缩放与运行时权限处理
- 百度 OCR 接口调用与多帧识别结果投票
- 算式字符清洗、合法性校验及含括号四则运算求值
- 计算结果对 4 取模，并通过 TCP/IP 发送给机器人控制端
- Android 原生 TTS 语音播报和 UI 结果显示
- TCP 连接超时、断线检测与自动重连
- Vuforia 图像目标识别、物资块排序及颜色编号发送

## 开发环境

- Unity `2022.3.62f3c1`
- C# / UGUI
- Android（最低 API Level 30，ARM64，IL2CPP）
- Vuforia Engine `11.4.4`
- 百度 OCR API
- Tesseract OCR

## 快速开始

1. 安装 Git LFS，并克隆本仓库。
2. 使用 Unity `2022.3.62f3c1` 打开项目。
3. 在 Unity 中重新配置本机的 Vuforia License Key。许可证文件不会提交到公开仓库。
4. 在场景中选中挂载 `CameraTest` 的对象，在 Inspector 中填写自己的百度 OCR `API Key` 和 `Secret Key`。
5. 配置机器人控制端 IP；TCP 默认端口为 `12345`。
6. 打开 `Assets/Scenes/Main.unity`，切换至 Android 平台后构建 APK。

## 识别与结果调用流程

```text
手机摄像头
  -> OCR 识别
  -> 算式清洗与求值
  -> 多帧多数投票
  -> 结果对 4 取模
  -> TCP 发送 0/1/2/3
  -> Android UI 显示与 TTS 播报
```

## 安全说明

仓库不包含 GitHub 密码、百度 OCR 密钥或 Vuforia License Key。请仅在本地 Unity Inspector 或对应平台的安全配置中填写凭据，不要将真实密钥提交到公开仓库。
