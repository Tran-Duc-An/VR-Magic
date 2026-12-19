# HandSpells — phiên bản PC (webcam / điện thoại)

Mục tiêu: chơi HandSpells trên PC màn hình phẳng, chỉ cần webcam của PC hoặc điện thoại.
Không cần Quest. Bản Quest vẫn giữ nguyên; hai bản dùng chung toàn bộ pipeline từ
`HandTrackingHub` trở xuống.

## 1. Kiến trúc

```
WebCamTexture ──► WebcamCapture ──► IHandLandmarkProvider ──► WebcamHandSource : IHandSource ──► HandTrackingHub ──► GestureEngine ...
  (webcam PC hoặc         │            InferenceHandLandmarkProvider (Inference Engine, trong Unity)
   điện thoại làm         │            [sau] UdpHandLandmarkProvider (app Android MediaPipe, UDP :5007)
   webcam ảo)             │
                          └──► HUD: preview camera + skeleton
```

- `HandLandmarkFrame`: một tay, một khung hình, 21 điểm MediaPipe: toạ độ ảnh (0..1),
  world landmarks (mét, gốc ở tâm tay), presence, handedness. Không phụ thuộc nguồn.
- `IHandLandmarkProvider`: thứ gì cũng có thể cấp landmark (mô hình trong Unity, app phone, replay).
- `LandmarkHandConverter` (thuần, có test): landmark → `HandSample`.
  - Curl ngón: từ world landmarks, giống cách `XRHandsSource` cộng góc gập.
  - Hướng lòng bàn tay: cổ tay, MCP ngón trỏ, MCP ngón giữa, MCP ngón út.
  - Vị trí 3D: giải bình phương tối thiểu tịnh tiến T sao cho world landmarks + T chiếu
    đúng lên toạ độ ảnh (camera pinhole, FOV đã biết). Bền với phối cảnh hơn cách đo
    độ dài một xương.
- `WebcamHandSource`: chọn trái/phải, làm mượt (One Euro filter), đổi từ không gian camera
  sang thế giới qua một camera ảo đặt trước mặt người chơi (`cameraAnchor`, hoặc tự đặt theo
  `BodyFrame`).
- Điện thoại: dùng làm webcam ảo (Windows Phone Link, macOS Continuity Camera, DroidCam,
  Iriun). Không cần app riêng ở giai đoạn đầu. Không dùng trang web trên phone: trình duyệt
  chỉ mở camera qua HTTPS, và trang HTTPS không được kết nối `ws://` trong LAN.

## 2. Mô hình

Unity Inference Engine (`com.unity.ai.inference`), hai mô hình MediaPipe dạng ONNX:

- Palm detector (BlazePalm, 192×192, input [0,1]): 2016 anchor, mỗi anchor 1 box + 7 keypoint; score là logit.
- Hand landmark (224×224): 21 điểm ảnh, presence, handedness, 21 world landmarks.

Code chỉ biên dịch khi có package (`HANDSPELLS_INFERENCE` qua `versionDefines` trong asmdef).
File mô hình gán trong Inspector; thiếu mô hình thì provider báo lỗi một lần và không chạy.

Giai đoạn 1 cắt ảnh trên CPU (bilinear, xoay theo ROI) rồi tạo tensor. Đơn giản, đủ cho 30 fps.

## 3. Hệ toạ độ

- Không gian camera (OpenCV): x phải, y xuống, z ra xa camera. MediaPipe dùng hệ này.
- Đổi sang Unity: `(x, -y, z)`, rồi `cameraAnchor.TransformPoint`.
- `cameraAnchor` nằm trước người chơi, nhìn ngược về phía người chơi. Mặc định trong body frame:
  `(0, -0.15, 0.65)`, xoay 180° quanh trục Y.
- Ảnh không lật gương khi đưa vào mô hình. Preview trên HUD lật gương cho dễ nhìn.

## 4. Các bước

### Bước 1 — Nguồn webcam (đang làm)
- [x] `HandLandmarkFrame`, `IHandLandmarkProvider`, `LandmarkHandConverter` + EditMode test.
- [x] `WebcamCapture` (chọn thiết bị, độ phân giải, fps).
- [x] `WebcamHandSource` (gán trái/phải, One Euro filter, camera ảo).
- [x] `InferenceHandLandmarkProvider` (palm detect → ROI → landmark, tối đa 2 tay).
- [x] Thêm package `com.unity.ai.inference`, `versionDefines`.
- [x] Tải mô hình ONNX vào `Assets/HandSpells/Models/` (Unity, Apache-2.0; input [0,1] NHWC).
- [x] Rig webcam trong `HandSpellTest` (menu `Tools/Hand Spells/Add Webcam Rig to Open Scene`, `WebcamPreview`).
- [ ] Thử với camera thật (máy dev hiện không có `/dev/video*`).

### Bước 2 — Rig desktop và build
- [ ] Rig camera cố định / góc nhìn thứ ba, `head` là transform ảo.
- [ ] `AimMode.Gaze` trên desktop: hướng ngón trỏ hoặc chuột.
- [ ] Tắt "Initialize XR on Startup" cho Standalone.
- [ ] Menu `Tools/Hand Spells/Build Desktop Scene`.
- [ ] HUD: preview camera + skeleton, hiệu chỉnh (giơ hai tay đặt khoảng cách gốc), cảnh báo thiếu sáng.

### Bước 3 — Chỉnh cử chỉ cho webcam
- [ ] `PushForward` / `PullBack` (trục Z) kém tin cậy: thêm ngưỡng riêng theo platform
  hoặc map sang motion khác bằng data asset.
- [ ] Nới `window` cho độ trễ 50–100 ms.
- [x] Bỏ palm detector khi đã track đủ tay (ROI từ landmark khung trước; chạy lại mỗi 10 khung).
- [ ] Readback bất đồng bộ, crop trên GPU.

### Sau này
- [ ] `UdpHandLandmarkProvider` cho app Android (protocol M3 trong `HAND_GESTURE_SPELL_PLAN.md`).

## 5. Rủi ro

| Rủi ro | Cách xử lý |
|---|---|
| Độ sâu từ một camera kém | Giải tịnh tiến từ world landmarks; motion trục Z có ngưỡng riêng |
| Nhầm trái/phải | Hai tay: theo vị trí X. Một tay: liên tục với khung trước, rồi mới tới nhãn của mô hình |
| Hai tay che nhau (Clap, Contact) | Confidence giảm thì điểm cử chỉ giảm (đã có sẵn) |
| Thiếu sáng, phông nền rối | Cảnh báo trên HUD theo presence trung bình |
| Tải GPU trên laptop yếu | Backend chọn được (GPU/CPU), độ phân giải đầu vào thấp, bỏ detector khi đang track |
