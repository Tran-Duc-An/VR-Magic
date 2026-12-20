# VR-Magic (HandSpells)

Dự án Unity: niệm phép bằng cử chỉ tay. Ấn tay (hình dạng bàn tay) × chuyển động → chiêu thức × nguyên tố → hiệu ứng (VFX).
Hiện chỉ dùng **tay phải**. Thiết kế chi tiết: [docs/HAND_GESTURE_SPELL_PLAN.md](docs/HAND_GESTURE_SPELL_PLAN.md) (bảng chiêu ở §2.11).

## Yêu cầu

| Thành phần | Phiên bản / ghi chú |
|---|---|
| Unity | **6000.3.16f1** (đúng bản này, cài qua Unity Hub) |
| Git | Phải có trong `PATH`: Unity tải package `com.coplaydev.unity-mcp` từ git |
| Render pipeline | URP 17.3 (tự cài theo `Packages/manifest.json`) |
| Kính VR (tuỳ chọn) | Meta Quest qua Quest Link (OpenXR + XR Hands) |
| Webcam (tuỳ chọn) | Python 3.10+, `bash`, `curl` (Linux / macOS) |

## Cài đặt

1. Clone repo:

   ```bash
   git clone https://github.com/Tran-Duc-An/VR-Magic.git
   ```

2. Mở Unity Hub → **Add project from disk** → chọn thư mục vừa clone → mở bằng Unity **6000.3.16f1**.
3. Lần mở đầu tiên Unity tải package và import lại toàn bộ asset (thư mục `Library/` không có trong repo), mất vài phút.
4. Kiểm tra cửa sổ **Console** không có lỗi đỏ. Nếu báo lỗi package `unity-mcp`, cài Git rồi mở lại Unity (package này chỉ phục vụ công cụ AI trong editor, không ảnh hưởng game).

## Chạy thử

Mở một trong hai scene rồi nhấn **Play**:

- `Assets/HandSpells/Scenes/HandSpellTest.unity`: scene thử đơn giản.
- `Assets/HandSpells/Scenes/HandSpellArena.unity`: đấu trường có cảnh vật thật.

Hiệu ứng phép được sinh bằng code lúc chạy (`Assets/HandSpells/Scripts/VFX`), không cần tải thêm gì.

Nếu scene bị lỗi hoặc thiếu, tạo lại bằng menu **Tools → Hand Spells → Create Default Assets**, rồi **Build Test Scene** hoặc **Build Arena Scene (realistic)**.

### Cách 1: Bàn phím (không cần kính, không cần webcam)

Dùng `SimulatedHandSource`. Bảng điều khiển hiện trên màn hình Game.

| Phím | Tác dụng |
|---|---|
| `Q` / `E` | Chọn / bỏ chọn tay trái / tay phải |
| `0`–`9` | Đặt ấn tay cho tay đang chọn |
| `F` | Đẩy tới |
| `U` | Vung lên |
| `J` / `L` | Quét trái / quét phải |
| `G` | Đập xuống |
| `B` | Kéo về |
| `C` | Vẽ vòng tròn |
| `V` | Ấn xuống |
| `H` | Hất |
| `O` / `P` | Tách hai tay / chụm hai tay |
| `K` | Bật / tắt chắp tay |
| `T` | Giả lập mất tracking |
| `Space` | Chạy / dừng demo tự động |

### Game dungeon "Crank Knight" (đạp crank + cử chỉ tay)

Scene `Assets/LHAN/Scenes/LHAN.unity` (menu **Tools → LHAN → Build LHAN Scene**; Sprout Lands pixel UI, 3 debug windows HAND POSE / HEAD / EYES and an in-game video simulator (English only)):
game 3D góc nhìn thứ ba kiểu Soul Knight. Mở app **CrankLink** (repo `bike-crank-imu`) và kết nối bảng
(hoặc **Demo Signal**), giữ **Settings ▸ Sharing** bật — game đọc `http://localhost:8765/latest` để đạp xe
tiến/lùi. Cử chỉ tay dùng camera Mac qua Apple Vision (`scripts/vision_hand/run.sh`, tự chạy khi Play).
Cùng camera đó cũng theo dõi mặt / đầu / mắt (Apple Vision `VNDetectFaceLandmarksRequest`, UDP 5066):
nhìn trái/phải (mắt + đầu) = rẽ và ngắm theo hướng nhìn như game eye-tracking, nhìn lên/xuống = nghiêng camera,
nháy mắt = lướt (Blink Dash), há miệng = Shout đẩy lùi quái.
Chi tiết + tài nguyên Apple: [docs/CRANK_KNIGHT.md](docs/CRANK_KNIGHT.md).

### Cách 2: Meta Quest (Quest Link)

1. Cài Meta Quest Link trên PC, cắm kính, bật Link.
2. Trong kính bật **Hand tracking**.
3. Nhấn Play trong Unity. `XRHandsSource` đọc tay qua OpenXR.

### Cách 3: Webcam (MediaPipe, Linux / macOS)

Webcam dùng một chương trình Python (`scripts/hand_bridge`) gửi toạ độ tay sang Unity qua UDP cổng `5065`.

- Khi nhấn Play, `HandBridgeLauncher` (trên GameObject Webcam) tự chạy `scripts/hand_bridge/run.sh` và tắt nó khi dừng Play.
- Lần chạy đầu, `run.sh` tự tạo môi trường `.venv`, cài thư viện trong `requirements.txt` và tải model `hand_landmarker.task`. Cần có mạng.

Chạy tay để thử trước (webcam laptop là `--source 0`, `--show` mở cửa sổ xem trước):

```bash
scripts/hand_bridge/run.sh --source 0 --show
```

Nguồn camera mặc định là luồng điện thoại (app Android **IP Webcam**). Đổi bằng `--source <url>`, hoặc điền vào ô arguments của `HandBridgeLauncher` trong Inspector. Xem các tuỳ chọn khác:

```bash
scripts/hand_bridge/run.sh --help
```

**Windows:** `run.sh` cần bash nên không tự chạy. Chạy tay trong PowerShell trước khi nhấn Play:

```powershell
cd scripts\hand_bridge
python -m venv .venv
.venv\Scripts\pip install -r requirements.txt
mkdir models
curl.exe -L -o models\hand_landmarker.task https://storage.googleapis.com/mediapipe-models/hand_landmarker/hand_landmarker/float16/latest/hand_landmarker.task
.venv\Scripts\python bridge.py --source 0 --show
```

## Cấu trúc thư mục

| Đường dẫn | Nội dung |
|---|---|
| `Assets/HandSpells/Scripts` | Code: nguồn tay → nhận cử chỉ → niệm phép → VFX |
| `Assets/HandSpells/Data` | ScriptableObject: ấn tay, chuyển động, chiêu, nguyên tố |
| `Assets/HandSpells/Scenes` | Scene thử và đấu trường |
| `Assets/Environment` | Model / texture cảnh vật (photogrammetry) |
| `scripts/hand_bridge` | Bridge webcam MediaPipe (Python) |
| `docs` | Tài liệu thiết kế |
