# Hand Gesture Spell System — Architecture & Plan

Tài liệu này gom toàn bộ thiết kế cho hệ thống "cast phép bằng tay" của Cycling-to-Walking:
hand tracking bằng Meta Quest, camera điện thoại đặt phía trước để bổ sung tracking, nhận diện
ấn + động tác (1 tay hoặc 2 tay), và hiệu ứng/feedback cho phép.

Liên quan: [`CLAUDE.md`](CLAUDE.md) (kiến trúc locomotion hiện có), [`PIPELINE.md`](PIPELINE.md)
(UDP với Python/ESP32), [`IK_ARCHITECTURE.md`](IK_ARCHITECTURE.md) (IK tay/chân).

---

## 1. Mục tiêu & ràng buộc

**Mục tiêu**
- Người chơi đạp xe để di chuyển (hệ thống hiện có), dùng tay để cast phép.
- Phép = **ấn (hình dáng tay)** × **số tay (1 hoặc 2)** × **động tác (vung lên, vung ngang, đẩy ra trước, ...)**.
- Thêm ấn / động tác / phép mới **chỉ bằng asset (ScriptableObject)**, không sửa code.
- Phép có cảm giác lực: hiệu ứng thị giác, âm thanh, rung, phanh pedal giật.
- Ghi lại số liệu biên độ/tốc độ tay cho mục đích phục hồi chức năng (scene `Parkinson.unity`).

**Ràng buộc**
- Unity 6000.3.16f1, URP, OpenXR 1.15.1, XRI 3.3.2, chạy qua Quest Link (GPU PC).
- Quest mất tracking khi tay ra ngoài FOV (giơ cao quá đầu, ra hai bên), tay che nhau, vung nhanh.
- Người dùng ngồi trên xe đạp → vị trí người gần như cố định (thuận lợi cho camera ngoài).
- Giữ quy tắc kiến trúc hiện có: gameplay chỉ phụ thuộc interface, không đọc thẳng nguồn dữ liệu.

---

## 2. Kiến trúc tổng thể

```
 ┌──────────────┐   ┌──────────────────────┐
 │ Meta Quest   │   │ Phone (trước mặt)     │
 │ XR Hands     │   │ MediaPipe Hand+Pose   │
 └──────┬───────┘   └──────────┬───────────┘
        │                      │ UDP :5007 (landmarks, không gửi ảnh)
        ▼                      ▼
  QuestHandSource       PhoneHandSource        KeyboardHandEmu / ReplayHandSource
        └───────────┬──────────┘                        │
                    ▼  (IHandSource)                     │
            CameraCalibrator ──► HandFusion ◄────────────┘
                                   │  HandState (pose, vel, confidence, source/joint)
                                   ▼
                           FeatureExtractor  → GestureFrame (body frame)
                                   ▼
          ┌──────────── Detectors ─────────────┐
          │ PoseScorer  MotionScorer  Relation │   (đọc *Def assets)
          └────────────────┬───────────────────┘
                           ▼
                    GestureMatcher  → GestureEvent {id, strength, origin, dir}
                           ▼
                    SpellResolver   (bảng tổ hợp + override) → SpellDef
                           ▼
       SpellCaster ─► VFX template × ElementStyle, Audio, Haptics (ESP32-C6),
                      Brake pulse (SET_FORCE), Avatar recoil (IK)
                           ▼
                    SessionMetrics (biên độ, tốc độ, số lần, độ chính xác) → CSV

 Song song: HandArmIKBridge — blend tay avatar giữa tay tracking và arm-swing IK hiện có.
```

### 2.1 Input layer

```csharp
public interface IHandSource {
    string Name { get; }
    bool TryGetHand(Handedness side, out RawHand hand);  // 26 joints, confidence, timestamp
    event Action<Handedness, RawHand> OnHandUpdated;
}
```

| Nguồn | Mô tả |
|---|---|
| `QuestHandSource` | `com.unity.xr.hands`, 26 joint/tay, confidence từ XR Hands + Meta Hand Tracking Aim. |
| `PhoneHandSource` | Nhận UDP :5007, map 21 landmark MediaPipe → khung joint chung, áp extrinsic từ `CameraCalibrator`. |
| `KeyboardHandEmu` | Test không đeo kính (giống `KeyBoardEmu` hiện có). |
| `ReplayHandSource` | Phát lại CSV đã ghi, dùng cho test tự động và chỉnh ngưỡng. |

### 2.2 Phone app (camera đặt phía trước)

- Đặt trên giá trước xe, cách 1–1.5 m, ngang ngực, camera sau, 60 fps nếu có.
- **Android native (Kotlin) + MediaPipe Tasks**: Hand Landmarker (21 điểm, img + world 3D, score,
  handedness) và Pose Landmarker (vai, khuỷu, cổ tay). iOS sau nếu cần (Apple Vision).
- Ảnh xử lý trên máy, **chỉ gửi landmark** (quyền riêng tư bệnh nhân).
- Màn hình điện thoại: preview camera + skeleton + trạng thái, cho người giám sát.

**Giao thức UDP :5007** (text, 1 dòng/tay/frame, latest-wins):
```
HAND,t=<ms>,seq=<n>,side=L,score=0.93,img=x,y,z*21,world=x,y,z*21
POSE,t=<ms>,seq=<n>,lm=x,y,z,vis*N
PING,t=<ms>  /  PONG,t=<ms>,t_phone=<ms>     ← đồng bộ đồng hồ kiểu NTP
```

### 2.3 Calibration & Fusion

- **Scale chiều sâu**: Quest biết kích thước xương thật → `z ≈ f · palmLength_real / palmLength_px`.
- **Extrinsic phone → XR Origin**: thu cặp điểm (cổ tay, gốc ngón) lúc cả hai nguồn tin cậy cao,
  giải Kabsch + RANSAC; tinh chỉnh liên tục trong game; HUD hiện sai số (mm).
- **Ghép trái/phải theo khoảng cách vị trí**, không tin handedness của MediaPipe.
- **Fusion theo joint**: trọng số = confidence Quest vs confidence phone × hệ số góc nhìn;
  chuyển nguồn mượt trong 100–150 ms.
  - Dáng ngón: Quest; mất track → phone (curl từ world landmarks, không phụ thuộc góc nhìn).
  - Vị trí cổ tay: Quest; mất track → phone + ngoại suy vận tốc để bù trễ 60–100 ms.
  - Khuỷu/vai: Pose của phone.

### 2.4 Feature layer

```csharp
public struct HandFeatures {
    public bool Tracked; public float Confidence;
    public FingerArray<float> Curl, Spread;
    public Vector3 PalmNormal, PalmPos, PalmVel;     // body frame
}
public struct BimanualFeatures {
    public float PalmDistance, PalmsFacing, VelocitySymmetry;
    public Vector3 Midpoint, MidVel;
}
public struct GestureFrame {
    public double Time;
    public HandFeatures Primary, Secondary;          // Primary/Secondary, không phải Left/Right
    public BimanualFeatures Both;
}
```
- **Body frame**: gốc vai/đầu → "vung lên" không đổi khi người ngồi lệch hoặc quay đầu.
- **Primary/Secondary**: hỗ trợ người thuận tay trái, phép tự lật gương.

### 2.5 Gesture definitions (data-driven)

```csharp
HandPoseDef         : CurlRange[5], PalmFacing constraint, HoldTime
MotionDef           : Subject (Hand | Midpoint | Separation), Direction (body frame),
                      MinSpeed, MinDistance, AngleTolerance, Shape, CustomMatcher (DTW/ML sau)
BimanualRelationDef : DistanceRange, MinPalmsFacing, Symmetry (Same|Mirrored|Opposite|Any)
GestureDef          : Primary HandSlot{Pose, Motion}, Secondary HandSlot (null = 1 tay),
                      Relation, Mirrorable, Phases[] (Charge → Release → combo...), PriorityBonus
```
- 1 tay + động tác: chỉ `Primary`.
- 2 tay + động tác: `Primary` + `Secondary` + `Relation` + `JointMotion`
  (`Midpoint` = hai tay cùng đẩy, `Separation` = kéo giãn / ép lại).
- Combo: thêm `Phases`.

### 2.6 Matcher

- Mọi ràng buộc trả **điểm mềm 0..1**; tổng = tích × confidence từ Fusion.
- Mỗi `GestureDef` một state machine (Idle → Charging → Released), chạy song song.
- **Quyết định lúc Release**, không lúc Charge → tay thứ hai có thời gian tham gia.
- Xung đột: độ cụ thể (2 tay > 1 tay, nhiều ràng buộc hơn) → điểm → `PriorityBonus`.
  Cửa sổ chờ ~100 ms trước khi kích phép 1 tay nếu tay kia đang vào ấn.
- Scale: index `GestureDef` theo cặp (PosePrimary, PoseSecondary).

### 2.7 Spell layer

```csharp
public struct GestureEvent {
    public string GestureId; public Handedness PrimarySide;
    public float Strength; public Vector3 Origin, Direction;
}
```
- `SpellResolver`: **bảng tổ hợp** Element(ấn) × Form(động tác) × số tay → `SpellDef`,
  cộng **bảng override** cho phép đặc biệt. Đổi/cân bằng phép không đụng nhận diện.
- Mana: cadence đạp xe đều → hồi mana nhanh (dual-task chân + tay).

**Hệ phép:** đã thay bằng mô hình v2 (nguyên tố theo tay, chiêu theo ấn) — xem [§2.11](#211-mô-hình-spell-v2-đã-chốt).

### 2.8 VFX & feedback

- **5 nhịp mỗi phép**: Anticipation (giữ ấn) → Release (1–3 frame) → Travel → Impact
  (hitstop 50–80 ms, shockwave, mảnh vụn, decal) → Aftermath (khói, tàn lửa).
- **Template × style**: 5 prefab Form (Projectile, Beam, Wall, AoE, Shield) × 6 `ElementStyle`
  (gradient, texture hạt, mesh mảnh vụn, bộ âm, kiểu chuyển động) ≈ 30 hiệu ứng từ 11 asset.
- `Strength` điều khiển kích thước, số hạt, độ to âm, độ rung.
- **Lực thật**: rung ESP32-C6 khi phóng/trúng; `SET_FORCE` giật một nhịp khi cast phép lớn;
  avatar recoil qua IK.
- **Âm thanh 3 lớp** (thump trầm / chất liệu / sparkle), spatial audio.
- **VR comfort**: không rung camera (rung thế giới), lóe sáng ngắn và dịu (người lớn tuổi),
  không đặt hiệu ứng sát mặt.
- Quest Link → VFX Graph được. Nếu chuyển standalone Quest → Particle System + unlit additive, < ~2k hạt.
- Tài nguyên: Kenney Particle Pack (CC0), gói VFX miễn phí Asset Store, texture qua
  `unityMCP.generate_image`, âm qua `generate_audio`, mesh qua Blender MCP.

### 2.9 Avatar arm integration

- `HandArmIKBridge`: khi tay tracking tin cậy → IK tay avatar theo tay thật;
  khi mất cả hai nguồn → blend về arm-swing của `IKController.Arms` / `StairArms` / `SlopeArms`.
- Blend weight = confidence sau Fusion, có smoothing.

### 2.10 Rehab metrics

`SessionMetrics` ghi mỗi `GestureEvent`: biên độ, tốc độ đỉnh, thời gian giữ ấn, số lần thành công/thất bại,
nguồn tracking → CSV theo phiên trong `docs/data/` (hoặc thư mục cấu hình được).

---

### 2.11 Mô hình spell v2 (đã chốt)

> **Hiện tại: chế độ chỉ tay phải** (`HandTrackingHub.rightHandOnly = true`, mặc định). Camera
> (MediaPipe) hay nhầm tay trái/phải, nên chỉ tay phải được tạo ấn và thi triển. Hub luôn báo tay
> trái untracked, webcam source gán mọi tay thấy được thành tay phải (bỏ qua nhãn handedness;
> 2 tay trong khung thì giữ tay gần vị trí tay phải trước đó). Hệ quả: không có chiêu 2 tay,
> không có cường hóa/dung hợp, chỉ 1 nguyên tố (hàng Right trên HUD). Code và asset 2 tay vẫn giữ
> nguyên; tắt `rightHandOnly` để bật lại. Bảng "Chiêu tay phải" bên dưới là moveset đang dùng.

Bản v1 gắn nguyên tố vào ấn và dùng một bảng động tác chung, nên mọi nguyên tố hành xử giống
nhau (chỉ khác màu) và không làm được cử chỉ đổi dáng giữa chừng (vd. ngửa tay rồi vỗ). v2 tách
thành **3 trục độc lập**:

| Trục | Quyết định | Thuộc về |
|---|---|---|
| **Nguyên tố** | Tính chất: status, vật lý, hình, tiếng | Trạng thái của **từng tay** (1 nguyên tố/tay tại một thời điểm) |
| **Hình tay (ấn)** | Chiêu: hình dạng phép + cách đi tới mục tiêu | Ấn, không gắn nguyên tố |
| **Động tác** | Kích hoạt, hướng, lực | Token cử chỉ |

- **Chọn nguyên tố**: tạm thời bằng chuột trên HUD (`HandLoadout`) hoặc loadout trước khi vào
  scene. Cử chỉ chọn nguyên tố để sau.
- **1 tay**: chiêu của ấn, tô theo trait của nguyên tố tay đó. Code chiêu chỉ đọc trait
  (`explode`, `gravity`, `chain`, `pierce`, `homing`, `solid`, `linger`, `status`…),
  không bao giờ `if element == Fire`.
- **2 tay cùng nguyên tố → Cường hóa (tier 2)**: power/size lớn hơn, trait cấp 2
  (chain +2, nổ ×1.5, status ×1.5…).
- **2 tay khác nguyên tố → Dung hợp**: `FusionTable(A, B)` → nguyên tố lai có trait riêng.
- **Phản ứng xuyên phép**: status còn trên mục tiêu phản ứng với status mới (`ReactionDef`).

**Scale**: thêm 1 ấn = viết chiêu của ấn đó, tự chạy với mọi nguyên tố. Thêm 1 nguyên tố = khai
báo trait + các dòng dung hợp, tự chạy với mọi ấn. S ấn × E nguyên tố, 2 tay có E + E(E−1)/2
tổ hợp nguyên tố.

#### Ngữ pháp cử chỉ (token)

Sau khi ấn được giữ đủ lâu (armed), engine thử các `AbilityDef` của ấn đó. Mỗi ability có
**trigger**:

| Trigger | Ý nghĩa |
|---|---|
| `Stroke` | Vung theo hướng (1 tay: lòng bàn tay; 2 tay: trung điểm, khoảng cách, hoặc 1 tay neo + 1 tay kéo) |
| `Contact` | Hai tay lao vào nhau và chạm (< ~10 cm) |
| `Transition` | Đổi từ ấn A sang dáng B (vd. nắm → bung) |
| `Circle` | Vẽ vòng tròn |
| `Hold` | Giữ yên (chỉ khi tay kia không armed) |

Khi tay đang chuyển động nhanh, engine không đòi giữ nguyên ấn (dáng tay bị nhòe/đổi khi vung),
nên "ngửa tay rồi vỗ" hay "nắm rồi bung" đều hợp lệ.

#### Nguyên tố (6) — trait

| Nguyên tố | Trait | Status |
|---|---|---|
| Lửa | Nổ AoE | Burn |
| Nước | Bay vòng cung (trọng lực), đẩy lùi mạnh | Wet, Slow |
| Đất | Vật thể thật, nặng, chậm | Stun |
| Gió | Nhanh, xuyên, đẩy | Gust |
| Sét | Rất nhanh, nảy chuỗi | Shock |
| Ánh sáng | Tự đuổi mục tiêu | Blind |

#### Chiêu tay phải (moveset hiện tại, 5 ấn, 16 chiêu)

Chỉ 5 ấn có **hình ngón khác hẳn nhau**, không ấn nào dựa vào hướng lòng bàn tay:
**Nắm đấm, Xòe tay, Kiếm chỉ, Chụm tay, Súng**. Xòe tay nhận mọi hướng lòng bàn tay
(`palmFacing = Any`).

Hành động chỉ gồm:
- **Cú vung**: mỗi ấn chỉ có các cú vung **khác hướng** nhau, phân biệt bằng hướng, không bằng tốc độ.
- **Giữ yên**: 2 s (Beam 1.5 s). Thanh hold tích lũy khi lòng bàn tay nằm trong
  `holdRadius` (12 cm, lệch theo chiều sâu tính một nửa) quanh chỗ bắt đầu giữ và điểm ấn
  ≥ `holdShapeScore` (0.45). Lệch ngắn hơn `holdBreakGrace` (0.3 s) chỉ tạm dừng, không reset
  (MediaPipe rung vị trí/độ co ngón từng frame).
- **Vẽ vòng**: khoảng 300°, chỉ tính góc.

Cách dùng: giữ ấn 0.5 s cho vòng phép vẽ xong (ấn đã nạp), rồi mới làm hành động; động tác làm trước khi vòng hoàn chỉnh không được tính. Chiêu giữ yên: vòng ngoài vẽ dần theo thời gian giữ, khép kín thì chiêu phát.

| Ấn | Cú vung | Giữ yên | Vẽ vòng |
|---|---|---|---|
| Nắm đấm | đấm tới: **Bolt**; móc lên: **Pillar**; đập xuống: **Impact** | **Nova** | |
| Xòe tay | đẩy tới: **Wave**; vung ngang: **Sweep** | **Ward** | **Storm** |
| Kiếm chỉ | đâm tới: **Lance**; chém ngang: **Blade**; chém xuống: **Strike** | | **Ring** |
| Chụm tay | kéo về: **Arrow** | **Flash** | |
| Súng | đâm tới: **Shot** | **Beam** (1.5 s) | |

Ngưỡng cú vung (khoảng cách / tốc độ / cửa sổ):
- Đẩy tới: 0.18 m / 1.0 m/s / 0.45 s.
- Kéo về: 0.2 m / 1.2 m/s / 0.35 s.
- Đập xuống: 0.32 m / 1.4 m/s / 0.35 s.
- Móc lên: 0.25 m / 1.4 m/s / 0.35 s.
- Vung ngang (cả hai chiều): 0.35 m / 1.5 m/s / 0.35 s.

**Đã bỏ và lý do:**

| Đã bỏ | Lý do |
|---|---|
| Ngửa tay, Úp tay, Vuốt (`armable = false`) | Ngửa/Úp khó detect qua hướng lòng bàn tay; Vuốt trùng với tay hé mở. |
| Toàn bộ chiêu đổi hình tay (Transition) | Đổi hình tay hay bị nhận thành cast, nên Nova không bao giờ kích hoạt. Code Transition trong engine vẫn còn nhưng không asset nào dùng. |
| Tether, Greatbow | Na ná Arrow. |
| Orb, Rise, Quake, Crush, Zone, Geyser, Vortex, Rake | Thuộc các ấn đã bỏ. |

Asset vẫn giữ.

**Quy tắc thiết kế ấn**: các ấn phải khác hẳn nhau. Không dùng ấn ở vùng "tay thả lỏng/hé mở" (ngón co khoảng 0.35–0.75). Không dùng ấn chỉ khác nhau bằng hướng lòng bàn tay. Ấn mới phải có điểm chéo thấp (dưới khoảng 0.2) so với mọi ấn khác. Trong một ấn, không đặt hai cú vung cùng hướng khác tốc độ, và không đặt hai chiêu na ná nhau.

**Engine chống nạp nhầm**:
- Một ấn chỉ nạp khi điểm của nó thắng ấn đứng thứ hai ít nhất `armMargin` (0.2).
- Sau khi cast, hình tay đi qua trong cooldown (0.6 s) bị khóa, phải rời hình đó ít nhất 0.15 s mới nạp lại được.

#### Chiêu hai tay (tắt khi `rightHandOnly`)

| Ấn + động tác | Chiêu |
|---|---|
| 2 nắm đấm đập vào nhau | Detonate |
| 2 tay ngửa vỗ vào nhau | Crush |
| 2 lòng tay chụm (Joined) + đẩy | Beam |
| 2 xòe tay tách ra | Dome |
| 2 nắm đấm cùng đập xuống | Cataclysm |
| 2 tay cùng vẽ vòng | Storm |
| 2 kiếm chỉ tách ra | Cross |
| 1 tay chụm neo + tay kia kéo về | Greatbow |

#### Dung hợp (15)

| | Nước | Đất | Gió | Sét | Ánh sáng |
|---|---|---|---|---|---|
| **Lửa** | Hơi nước | Dung nham | Bão lửa | Plasma | Mặt trời |
| **Nước** | | Bùn | Băng | Bão điện | Thánh thủy |
| **Đất** | | | Bão cát | Từ lực | Pha lê |
| **Gió** | | | | Cuồng phong | Cực quang |
| **Sét** | | | | | Thánh quang |

#### Phản ứng

| Có sẵn | Trúng thêm | Kết quả |
|---|---|---|
| Wet | Shock | Electrocute: AoE giật điện + Stun |
| Burn | Wet | Steam: dập lửa, Blind |
| Burn | Gust | Wildfire: lửa lan sang mục tiêu gần |
| Freeze | Stun | Shatter: sát thương lớn |
| Shock | Burn | Overload: nổ nhỏ |

#### Triệu hồi (giai đoạn sau)

Ấn đan tay (`BiPoseDef`) chọn thú; nguyên tố của 2 tay quyết định thuộc tính (cùng = cấp 2,
khác = thú lai). Thú: Sói, Chim, Rùa, Rắn/Rồng, Golem. Quest tracking kém khi ngón đan nhau →
nhận dạng chủ yếu bằng vị trí/hướng tương đối 2 lòng bàn tay; camera điện thoại giúp nhiều nhất.

#### Data (ScriptableObject)

```
ElementDef     : màu, tiếng + trait (damage/speed/radius/knockback mul, explode, chain, pierce,
                 homing, gravity, solid, linger, statuses[])
FusionTable    : (A, B) → ElementDef lai
ReactionDef    : status có sẵn × status mới → sát thương thêm, AoE, status mới, tiêu hao
HandPoseDef    : độ gập 5 ngón + hướng lòng bàn tay + abilities[] (bộ chiêu 1 tay của ấn)
MotionDef      : stroke (hướng, quãng đường, tốc độ, cửa sổ)
AbilityDef     : ấn (+ấn tay kia, quan hệ) + trigger + TechniqueDef
TechniqueDef   : loại hiệu ứng (Projectile/Area/Sweep/Cone/Wall/Vortex/Shield/Beam/Crush) + tham số
SpellBook      : abilities 2 tay, FusionTable, reactions, hệ số 2 tay
HandLoadout    : nguyên tố hiện tại của mỗi tay
```

## 3. Cấu trúc thư mục

```
Assets/Scripts/Hands/
  Sources/      IHandSource, QuestHandSource, PhoneHandSource, KeyboardHandEmu, ReplayHandSource
  Fusion/       CameraCalibrator, HandFusion, HandState
  Bridge/       PhoneUdpReceiver, ClockSync
Assets/Scripts/Gestures/
  Core/         GestureFrame, FeatureExtractor, GestureMatcher, GestureEvent
  Defs/         HandPoseDef, MotionDef, BimanualRelationDef, GestureDef
  Matchers/     RuleMotionMatcher, (sau) DtwMotionMatcher
  Editor/       PoseCaptureTool, GestureDebugWindow
Assets/Scripts/Spells/
  SpellResolver, SpellDef, ElementStyle, SpellCaster, ManaController, SessionMetrics
  Feedback/     HapticsFeedback (ESP32-C6), BrakePulseFeedback, RecoilFeedback
Assets/Scripts/Movement/IKController.HandTracking.cs   (HandArmIKBridge, partial mới)
Assets/Data/Gestures/   Poses/ Motions/ Relations/ Gestures/
Assets/Data/Spells/     Spells/ Elements/
Assets/VFX/             Forms/ (5 prefab) Textures/ Audio/
Assets/Scenes/HandGestureTest.unity
Assets/Tests/EditMode/Gestures/   (replay CSV → assert GestureEvent)
mobile/hand-tracker-android/      (app Kotlin, repo con hoặc repo riêng)
```

---

## 4. Lộ trình & việc cần làm

### M0 — Chuẩn bị (0.5 tuần)
- [ ] Cài `com.unity.xr.hands`; bật OpenXR feature Hand Tracking Subsystem + Meta Hand Tracking Aim.
- [ ] Kiểm tra hand tracking chạy qua Quest Link (bật trong Meta Quest Link app).
- [ ] Tạo assembly definitions cho `Hands`, `Gestures`, `Spells`, tests.
- **Xong khi**: thấy tay trong Play mode qua Link.

### M1 — Scene test, chỉ Quest (1–1.5 tuần)
- [ ] `IHandSource`, `QuestHandSource`, `KeyboardHandEmu`.
- [ ] `HandFusion` bản tối giản (1 nguồn), `FeatureExtractor`, body frame.
- [ ] `HandPoseDef` + `PoseScorer`; 6 ấn đầu tiên.
- [ ] `PoseCaptureTool` (Editor): giữ dáng tay → sinh `HandPoseDef`.
- [ ] Scene `HandGestureTest`: XR Origin, hand visualizer, HUD (confidence, ấn hiện tại + điểm).
- [ ] Ghi `GestureFrame` ra CSV + `ReplayHandSource`.
- **Xong khi**: 6 ấn nhận diện ổn định (> 90% trên bản ghi), HUD hiển thị đúng.

### M2 — Động tác & phép (1.5 tuần)
- [ ] `MotionDef` + `RuleMotionMatcher` (Hand / Midpoint / Separation).
- [ ] `BimanualRelationDef`, `GestureDef`, `GestureMatcher` (state machine, soft score, conflict rules).
- [ ] `GestureEvent`, `SpellResolver` (bảng tổ hợp + override), `SpellDef`.
- [ ] 8 phép mẫu (≥ 3 phép 2 tay); target dummies trong scene.
- [ ] `GestureDebugWindow`: danh sách ứng viên + điểm theo thời gian thực.
- [ ] EditMode tests: mỗi `GestureDef` có bản ghi dương/âm.
- **Xong khi**: 8 phép cast được, không nhầm 1 tay/2 tay trên bộ test.

### M3 — Phone camera tracking (2 tuần)
- [ ] App Android: CameraX + MediaPipe Hand + Pose, gửi UDP :5007, PING/PONG, màn hình giám sát.
- [ ] `PhoneUdpReceiver`, `ClockSync`, `PhoneHandSource` (map 21 → joint chung).
- [ ] Skeleton phone hiển thị (màu khác) trong scene test.
- [ ] `CameraCalibrator`: scale theo kích thước tay Quest, Kabsch + RANSAC, refine liên tục.
- [ ] `HandFusion` đa nguồn: trọng số theo joint, blend 100–150 ms, ngoại suy vận tốc.
- [ ] Nút **giả lập mất tracking** (cắt Quest) + HUD nguồn từng joint, latency, sai số calib.
- **Xong khi**: sai số calib < 3 cm; khi cắt Quest, ấn vẫn nhận đúng và "vung lên quá đầu" được nhận.

### M4 — VFX & feedback (2 tuần)
- [ ] 5 prefab Form với đủ 5 nhịp; 6 `ElementStyle`.
- [ ] `SpellCaster` gắn `Strength` → scale hiệu ứng/âm/rung.
- [ ] Hitstop, shockwave, decal, âm 3 lớp spatial.
- [ ] `HapticsFeedback` (ESP32-C6), `BrakePulseFeedback` (`SET_FORCE` pulse qua `ICyclingBridge`), recoil IK.
- [ ] Kiểm tra comfort VR (không camera shake, độ sáng lóe).
- **Xong khi**: 30 tổ hợp có hiệu ứng; giữ 72/90 fps qua Link.

### M5 — Tích hợp gameplay & rehab (1.5 tuần)
- [ ] `IKController.HandTracking.cs` (`HandArmIKBridge`) blend với arm-swing hiện có.
- [ ] `ManaController` nối cadence từ `IMovementInput`.
- [ ] Đưa hệ phép vào scene Mountain/City/Hill; mục tiêu/kẻ địch đơn giản.
- [ ] `SessionMetrics` → CSV; màn hình tóm tắt cuối phiên.
- **Xong khi**: chơi trọn một phiên đạp + cast, có file số liệu.

### M6 — Mở rộng (sau)
- [ ] `DtwMotionMatcher` / model nhỏ train từ CSV đã ghi.
- [ ] Combo nhiều phase; cá nhân hóa ngưỡng theo người dùng (biên độ giới hạn).
- [ ] iOS app (Apple Vision); chế độ standalone Quest (Particle System).

---

## 5. Rủi ro & cách giảm

| Rủi ro | Giảm thiểu |
|---|---|
| Trễ của phone (60–100 ms) làm động tác lệch | Phone ưu tiên cho dáng ngón; vị trí ngoại suy; động tác ưu tiên Quest |
| Calib trôi khi giá điện thoại bị chạm | Refine liên tục, cảnh báo khi sai số > ngưỡng, nút calib lại |
| Nhầm phép 1 tay vs 2 tay | Quyết định lúc Release, cửa sổ chờ, quy tắc độ cụ thể, test replay |
| Ánh sáng/phông nền kém cho MediaPipe | Hướng dẫn đặt máy, kiểm tra score trên màn hình giám sát |
| Hiệu ứng nặng làm tụt fps VR | Budget hạt/phép, profiling mỗi milestone |
| Nhầm trái/phải khi lật gương | Ghép theo vị trí, không theo handedness của MediaPipe |

## 6. Câu hỏi còn mở

- App phone: repo riêng hay thư mục con trong repo này?
- Có cần chạy standalone trên Quest (không Link) trong năm nay không? (ảnh hưởng lựa chọn VFX)
- Đối tượng chính là bệnh nhân hay game chung? (ảnh hưởng độ khó, ngưỡng biên độ, cường độ hiệu ứng)
