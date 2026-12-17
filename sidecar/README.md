# sidecar

PC 端可选的 Python 服务（M2 起）：本地 ASR/TTS、重型视觉。属于“可选增强包”，需要 NVIDIA 显卡；推理优先使用 ONNX Runtime。通过 [`schema/`](../schema/) 定义的消息与运行时通信，不持有状态。背景见规格 §8.2、§18.1。
