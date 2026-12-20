// HandSpells Mac Vision bridge: Mac camera -> Apple Vision (hand pose + face landmarks/head pose)
// -> UDP -> Unity. One process, one camera, two packets:
//
// 1) Hands  -> udp 5065 ("HSB1"): same packet as scripts/hand_bridge/bridge.py, so the rest of the
//    hand pipeline (UdpHandLandmarkProvider -> WebcamHandSource -> GestureEngine -> SpellCaster)
//    is unchanged. Apple Vision hand pose is WWDC 2020 session 10653.
// 2) Face   -> udp 5066 ("HSF1"): head rotation (yaw/pitch/roll), eye openness (blink), pupil
//    position inside the eye (approximate gaze), mouth open, face box + eye / pupil boxes for the
//    debug view. Read by UdpFaceTracker.
// 3) Debug windows: three separate macOS windows (AppKit: hand pose, head, eyes) owned by this process, not drawn inside
//    the game window: "HAND TRACKING" (mirrored camera + hand skeleton) and "LOOK CAM" (mirrored
//    camera + face box, eye contours, pupils, gaze marker). They start hidden; the game menu bar
//    on/off buttons send "VCW1" on udp 5068: byte 4 = window (0 hand pose, 1 head, 2 eyes), byte 5 = 1 show,
//    0 hide. The bridge stays usable when the game is closed (use --show-debug to open them).
//
// Hands packet (little endian), one per processed frame:
//   header : 4s magic "HSB1", uint32 seq, float64 capture_time, uint16 width, uint16 height,
//            float32 horizontal_fov, uint8 hand_count
//   hand   : float32 presence, float32 right_probability (the USER's right hand),
//            21 x (float32 u, float32 v)            image, normalized 0..1, y down
//            21 x (float32 x, float32 y, float32 z) world meters, x right, y down, z away, origin hand center
//
// Face packet (little endian), one per processed frame:
//   header : 4s magic "HSF1", uint32 seq, float64 capture_time, uint16 width, uint16 height,
//            float32 horizontal_fov, uint8 face_count
//   face   : 28 x float32: 0 presence, 1 yaw_deg (+ = user turns head to their RIGHT),
//            2 pitch_deg (+ = looking up), 3 roll_deg (+ = tilting to user's right),
//            4 left_eye_open, 5 right_eye_open (0 closed .. 1 open), 6 mouth_open (0..1),
//            7 gaze_x (+ = looking to user's RIGHT), 8 gaze_y (+ = looking up),
//            9 center_u, 10 center_v (face box center, 0..1, y down), 11 box_height, 12 box_width,
//            13 left_eye_u, 14 left_eye_v, 15 left_eye_w, 16 left_eye_h, 17 left_pupil_u, 18 left_pupil_v,
//            19 right_eye_u, 20 right_eye_v, 21 right_eye_w, 22 right_eye_h, 23 right_pupil_u, 24 right_pupil_v,
//            25..27 reserved (0). All u/v are 0..1, origin top-left, raw camera image.
//
// Vision gives hands in 2D: depth comes from the apparent palm size (9 cm palm length), world z = 0,
// so curls read from the joint angles in the image plane and Unity solves the palm position.
//
// Simulator: --video <file.mp4> [--loop] plays a recorded front-camera clip instead of the live camera and
// runs the same Vision requests on every frame, so gestures and head/eye look can be tested with a
// fixed, repeatable input. The three debug windows then show the clip with the tracking overlay.
//
// Usage: scripts/vision_hand/run.sh [--fov 65] [--port 5065] [--face-port 5066] [--debug-port 5068] [--no-face] [--show-debug] [--mirrored] [--flip-handedness] [--video file.mp4] [--loop] [--fps 30]
import AppKit
import AVFoundation
import CoreImage
import CoreMedia
import CoreVideo
import Foundation
import ImageIO
import Vision

let jointNames: [VNHumanHandPoseObservation.JointName] = [
    .wrist,
    .thumbCMC, .thumbMP, .thumbIP, .thumbTip,
    .indexMCP, .indexPIP, .indexDIP, .indexTip,
    .middleMCP, .middlePIP, .middleDIP, .middleTip,
    .ringMCP, .ringPIP, .ringDIP, .ringTip,
    .littleMCP, .littlePIP, .littleDIP, .littleTip,
]
let jointIndex: [VNHumanHandPoseObservation.JointName: Int] = {
    var m = [VNHumanHandPoseObservation.JointName: Int]()
    for (i, n) in jointNames.enumerated() { m[n] = i }
    return m
}()
let palmLengthMeters = 0.09          // wrist -> middle MCP, average adult hand
let minJointConfidence: Float = 0.2

func log(_ s: String) {
    print("[bridge] \(s)")
    fflush(stdout)
}

struct Options {
    var host = "127.0.0.1"
    var port: UInt16 = 5065
    var facePort: UInt16 = 5066
    var debugPort: UInt16 = 5068
    var faces = true
    var showDebug = false
    var fovOverride: Float = 0
    var mirrored = false
    var flipHandedness = false
    var videoPath: String? = nil
    var loop = false
    var videoFPS: Double = 0
}

func parseOptions() -> Options {
    var o = Options()
    var a = CommandLine.arguments.dropFirst()
    while let arg = a.popFirst() {
        switch arg {
        case "--host": if let v = a.popFirst() { o.host = v }
        case "--port": if let v = a.popFirst(), let p = UInt16(v) { o.port = p }
        case "--face-port": if let v = a.popFirst(), let p = UInt16(v) { o.facePort = p }
        case "--debug-port": if let v = a.popFirst(), let p = UInt16(v) { o.debugPort = p }
        case "--no-face": o.faces = false
        case "--show-debug": o.showDebug = true
        case "--fov": if let v = a.popFirst(), let f = Float(v) { o.fovOverride = f }
        case "--mirrored": o.mirrored = true
        case "--flip-handedness": o.flipHandedness = true
        case "--video": if let v = a.popFirst() { o.videoPath = v }
        case "--loop": o.loop = true
        case "--fps": if let v = a.popFirst(), let f = Double(v) { o.videoFPS = f }
        case "--help", "-h":
            print("Usage: run.sh [--host 127.0.0.1] [--port 5065] [--face-port 5066] [--debug-port 5068] [--no-face] [--show-debug] [--fov 65] [--mirrored] [--flip-handedness] [--video file.mp4] [--loop] [--fps 30]")
            exit(0)
        default: break
        }
    }
    return o
}

func appendLE<T: FixedWidthInteger>(_ data: inout Data, _ v: T) {
    var x = v.littleEndian
    withUnsafeBytes(of: &x) { data.append(contentsOf: $0) }
}

func appendLE(_ data: inout Data, _ v: Float) {
    appendLE(&data, v.bitPattern)
}

func appendLE(_ data: inout Data, _ v: Double) {
    appendLE(&data, v.bitPattern)
}

final class UdpSender {
    let fd: Int32
    var addr = sockaddr_in()
    init(host: String, port: UInt16) {
        fd = socket(AF_INET, SOCK_DGRAM, 0)
        addr.sin_len = UInt8(MemoryLayout<sockaddr_in>.size)
        addr.sin_family = sa_family_t(AF_INET)
        addr.sin_port = port.bigEndian
        addr.sin_addr.s_addr = inet_addr(host)
    }
    deinit { close(fd) }
    func send(_ data: Data) {
        data.withUnsafeBytes { raw in
            _ = withUnsafePointer(to: &addr) { ap in
                ap.withMemoryRebound(to: sockaddr.self, capacity: 1) { sa in
                    sendto(fd, raw.baseAddress, raw.count, 0, sa, socklen_t(MemoryLayout<sockaddr_in>.size))
                }
            }
        }
    }
}

// MARK: - Separate debug windows (AppKit)
// Three small macOS windows owned by the bridge process: HAND POSE (mode 0), HEAD (mode 1), EYES (mode 2).
// They are real windows on the desktop, separate from the game window. The game menu bar toggles
// them with "VCW1" packets on udp 5068.

/// One face snapshot for the HEAD and EYES windows. All u/v are 0..1, y down, raw (unmirrored) camera image.
struct DebugFace {
    var tracked = false
    var yaw: Float = 0, pitch: Float = 0, roll: Float = 0
    var gazeX: Float = 0, gazeY: Float = 0
    var leftOpen: Float = 0, rightOpen: Float = 0, mouth: Float = 0
    var centerU: Float = 0.5, centerV: Float = 0.5, boxW: Float = 0, boxH: Float = 0
    var leftEyeU: Float = 0, leftEyeV: Float = 0, leftEyeW: Float = 0, leftEyeH: Float = 0
    var leftPupilU: Float = 0, leftPupilV: Float = 0
    var rightEyeU: Float = 0, rightEyeV: Float = 0, rightEyeW: Float = 0, rightEyeH: Float = 0
    var rightPupilU: Float = 0, rightPupilV: Float = 0
}

final class DebugUI: NSObject {
    static let ink = NSColor(srgbRed: 43 / 255, green: 37 / 255, blue: 69 / 255, alpha: 1)
    static let muted = NSColor(srgbRed: 92 / 255, green: 85 / 255, blue: 128 / 255, alpha: 1)
    static let cream = NSColor(srgbRed: 255 / 255, green: 247 / 255, blue: 236 / 255, alpha: 1)
    static let lilac = NSColor(srgbRed: 236 / 255, green: 233 / 255, blue: 255 / 255, alpha: 1)
    static let groove = NSColor(srgbRed: 234 / 255, green: 223 / 255, blue: 212 / 255, alpha: 1)
    static let lilacGroove = NSColor(srgbRed: 219 / 255, green: 214 / 255, blue: 247 / 255, alpha: 1)
    static let butterBg = NSColor(srgbRed: 255 / 255, green: 248 / 255, blue: 225 / 255, alpha: 1)
    static let butterGroove = NSColor(srgbRed: 235 / 255, green: 222 / 255, blue: 190 / 255, alpha: 1)

    private let lock = NSLock()
    private var frameImage: CGImage?
    private var handsPts: [[CGPoint]] = []
    private var rightProbs: [Float] = []
    private var handSeq: UInt32 = 0
    private var faceData = DebugFace()
    private var visibleFlags = [false, false, false]
    private var handWindow: NSWindow?
    private var headWindow: NSWindow?
    private var eyeWindow: NSWindow?
    private var handView: DebugCanvasView?
    private var headView: DebugCanvasView?
    private var eyeView: DebugCanvasView?

    struct Snapshot {
        var frame: CGImage?
        var hands: [[CGPoint]]
        var right: [Float]
        var seq: UInt32
        var face: DebugFace
    }

    /// True while at least one debug window is open; camera images are converted only then.
    var wantsFrame: Bool {
        lock.lock(); defer { lock.unlock() }
        return visibleFlags[0] || visibleFlags[1] || visibleFlags[2]
    }

    // ---------- windows (main thread) ----------

    func setupWindows() {
        let app = NSApplication.shared
        app.setActivationPolicy(.accessory) // no Dock icon, no menu bar
        let size = NSSize(width: 424, height: 332)
        handWindow = makeWindow(title: "LHAN — HAND POSE", mode: 0, size: size)
        headWindow = makeWindow(title: "LHAN — HEAD", mode: 1, size: size)
        eyeWindow = makeWindow(title: "LHAN — EYES", mode: 2, size: size)
        placeWindows(size)
    }

    private func makeWindow(title: String, mode: Int, size: NSSize) -> NSWindow {
        let view = DebugCanvasView(frame: NSRect(origin: .zero, size: size), ui: self, mode: mode)
        let w = NSWindow(contentRect: NSRect(origin: .zero, size: size), styleMask: [.titled, .miniaturizable],
                         backing: .buffered, defer: false)
        w.title = title
        w.isReleasedWhenClosed = false
        w.isMovableByWindowBackground = true
        w.level = .floating
        w.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary]
        w.backgroundColor = mode == 0 ? DebugUI.cream : (mode == 1 ? DebugUI.lilac : DebugUI.butterBg)
        w.contentView = view
        if mode == 0 { handView = view } else if mode == 1 { headView = view } else { eyeView = view }
        return w
    }

    /// Top right of the main screen: HAND POSE, then HEAD and EYES to its left (wrapping to a second row
    /// when there is no room).
    private func placeWindows(_ size: NSSize) {
        guard let screen = NSScreen.main ?? NSScreen.screens.first else { return }
        let wins = [handWindow, headWindow, eyeWindow].compactMap { $0 }
        guard let first = wins.first else { return }
        let vf = screen.visibleFrame
        let gap: CGFloat = 12, margin: CGFloat = 16
        let h = first.frame.height
        var x = vf.maxX - size.width - margin
        var y = vf.maxY - h - margin
        for w in wins {
            if x < vf.minX + margin {
                x = vf.maxX - size.width - margin
                y -= h + gap
            }
            w.setFrame(NSRect(x: x, y: y, width: size.width, height: h), display: false)
            x -= size.width + gap
        }
    }

    func setVisible(_ idx: Int, _ show: Bool) {
        if Thread.isMainThread { apply(idx, show) }
        else { DispatchQueue.main.async { [weak self] in self?.apply(idx, show) } }
    }

    private func apply(_ idx: Int, _ show: Bool) {
        guard idx >= 0, idx < 3 else { return }
        let w = idx == 0 ? handWindow : (idx == 1 ? headWindow : eyeWindow)
        guard let w = w else { return }
        if show { w.orderFrontRegardless() } else { w.orderOut(nil) }
        lock.lock(); visibleFlags[idx] = show; lock.unlock()
        let name = idx == 0 ? "HAND POSE" : (idx == 1 ? "HEAD" : "EYES")
        log("debug window \(name) \(show ? "shown" : "hidden")")
        (idx == 0 ? handView : (idx == 1 ? headView : eyeView))?.needsDisplay = true
    }

    // ---------- data from the capture thread ----------

    func pushFrame(_ image: CGImage) {
        lock.lock(); frameImage = image; lock.unlock()
        redraw()
    }

    func pushHands(_ pts: [[CGPoint]], right: [Float], seq: UInt32) {
        lock.lock()
        handsPts = pts; rightProbs = right; handSeq = seq
        lock.unlock()
        redraw()
    }

    func pushFace(_ f: DebugFace) {
        lock.lock(); faceData = f; lock.unlock()
        redraw()
    }

    private func redraw() {
        if !wantsFrame { return }
        DispatchQueue.main.async { [weak self] in
            guard let s = self else { return }
            s.handView?.needsDisplay = true
            s.headView?.needsDisplay = true
            s.eyeView?.needsDisplay = true
        }
    }

    func snapshot() -> Snapshot {
        lock.lock(); defer { lock.unlock() }
        return Snapshot(frame: frameImage, hands: handsPts, right: rightProbs, seq: handSeq, face: faceData)
    }
}

final class DebugCanvasView: NSView {
    private weak var ui: DebugUI?
    private let mode: Int // 0 = HAND POSE, 1 = HEAD, 2 = EYES

    private static let dust = NSColor(srgbRed: 43 / 255, green: 37 / 255, blue: 69 / 255, alpha: 0.75)
    private static let peach = NSColor(srgbRed: 255 / 255, green: 179 / 255, blue: 122 / 255, alpha: 1)
    private static let pink = NSColor(srgbRed: 255 / 255, green: 143 / 255, blue: 174 / 255, alpha: 1)
    private static let butter = NSColor(srgbRed: 255 / 255, green: 226 / 255, blue: 122 / 255, alpha: 1)
    private static let mint = NSColor(srgbRed: 147 / 255, green: 230 / 255, blue: 182 / 255, alpha: 1)
    private static let sky = NSColor(srgbRed: 143 / 255, green: 214 / 255, blue: 255 / 255, alpha: 1)
    private static let lavender = NSColor(srgbRed: 194 / 255, green: 180 / 255, blue: 255 / 255, alpha: 1)
    private static let coral = NSColor(srgbRed: 255 / 255, green: 111 / 255, blue: 145 / 255, alpha: 1)

    // Same joint order as the hand packet: wrist 0, thumb 1-4, index 5-8, middle 9-12, ring 13-16, little 17-20.
    private static let bones: [(Int, Int)] = [
        (0, 1), (1, 2), (2, 3), (3, 4),
        (0, 5), (5, 6), (6, 7), (7, 8),
        (5, 9), (9, 10), (10, 11), (11, 12),
        (9, 13), (13, 14), (14, 15), (15, 16),
        (13, 17), (17, 18), (18, 19), (19, 20),
        (0, 17),
    ]

    init(frame: NSRect, ui: DebugUI, mode: Int) {
        self.ui = ui
        self.mode = mode
        super.init(frame: frame)
    }

    required init?(coder: NSCoder) { fatalError("init(coder:) is not used") }

    override var isFlipped: Bool { true }
    override var acceptsFirstResponder: Bool { false }

    private func fingerColor(_ j: Int) -> NSColor {
        switch j {
        case 1...4: return DebugCanvasView.peach
        case 5...8: return DebugCanvasView.pink
        case 9...12: return DebugCanvasView.butter
        case 13...16: return DebugCanvasView.mint
        case 17...20: return DebugCanvasView.sky
        default: return DebugCanvasView.lavender
        }
    }

    private static func font(_ px: CGFloat, _ weight: NSFont.Weight) -> NSFont {
        if let d = NSFont.systemFont(ofSize: px, weight: weight).fontDescriptor.withDesign(.rounded),
           let f = NSFont(descriptor: d, size: px) {
            return f
        }
        return NSFont.systemFont(ofSize: px, weight: weight)
    }

    /// Draws one text line; shrinks the font when the line is wider than maxWidth.
    private func text(_ s: String, x: CGFloat, y: CGFloat, px: CGFloat, weight: NSFont.Weight, color: NSColor, maxWidth: CGFloat? = nil) {
        var size = px
        var attrs: [NSAttributedString.Key: Any] = [.font: DebugCanvasView.font(size, weight), .foregroundColor: color]
        if let mw = maxWidth {
            let w = (s as NSString).size(withAttributes: attrs).width
            if w > mw, w > 0 {
                size = max(8, px * mw / w)
                attrs[.font] = DebugCanvasView.font(size, weight)
            }
        }
        (s as NSString).draw(at: NSPoint(x: x, y: y), withAttributes: attrs)
    }

    private func fit(_ size: NSSize, in rect: NSRect) -> NSRect {
        let s = min(rect.width / size.width, rect.height / size.height)
        let w = size.width * s, h = size.height * s
        return NSRect(x: rect.midX - w / 2, y: rect.midY - h / 2, width: w, height: h)
    }

    override func draw(_ dirtyRect: NSRect) {
        guard let ui = ui, let ctx = NSGraphicsContext.current?.cgContext else { return }
        let b = bounds
        let handMode = mode == 0, headMode = mode == 1, eyeMode = mode == 2
        (handMode ? DebugUI.cream : (headMode ? DebugUI.lilac : DebugUI.butterBg)).setFill()
        NSBezierPath(roundedRect: b, xRadius: 14, yRadius: 14).fill()

        let pad: CGFloat = 14, headerH: CGFloat = 30
        let header = handMode ? "HAND POSE" : (headMode ? "HEAD YAW / PITCH / ROLL" : "EYES + GAZE")
        text(header, x: pad, y: pad - 3, px: 15, weight: .heavy, color: DebugUI.ink)
        text("SEPARATE WINDOW", x: pad, y: pad + 14, px: 9, weight: .bold, color: DebugUI.muted)

        let area = NSRect(x: pad, y: pad + headerH, width: b.width - pad * 2, height: b.height - pad * 2 - headerH - 44)
        (handMode ? DebugUI.groove : (headMode ? DebugUI.lilacGroove : DebugUI.butterGroove)).setFill()
        NSBezierPath(roundedRect: area, xRadius: 12, yRadius: 12).fill()

        let snap = ui.snapshot()
        var img = area
        if let cg = snap.frame, cg.width > 0, cg.height > 0 {
            img = fit(NSSize(width: cg.width, height: cg.height), in: area)
            // Mirrored like a selfie view.
            NSGraphicsContext.saveGraphicsState()
            NSBezierPath(roundedRect: img, xRadius: 10, yRadius: 10).addClip()
            NSGraphicsContext.current?.imageInterpolation = .high
            let ns = NSImage(cgImage: cg, size: NSSize(width: cg.width, height: cg.height))
            ctx.saveGState()
            ctx.translateBy(x: img.maxX, y: 0)
            ctx.scaleBy(x: -1, y: 1)
            ns.draw(in: NSRect(x: img.minX, y: img.minY, width: img.width, height: img.height), from: .zero,
                    operation: .sourceOver, fraction: 1.0, respectFlipped: true, hints: nil)
            ctx.restoreGState()
            NSGraphicsContext.restoreGraphicsState()
        } else {
            text("NO CAMERA PREVIEW", x: area.minX + 12, y: area.midY - 6, px: 11, weight: .bold, color: DebugUI.muted)
        }

        // Image point (u, v) to view point, mirrored on screen (u = 1 - u).
        let point: (Float, Float) -> NSPoint = { u, v in
            NSPoint(x: img.minX + CGFloat(1 - u) * img.width, y: img.minY + CGFloat(v) * img.height)
        }

        if snap.frame != nil {
            if handMode {
                for pts in snap.hands where pts.count >= 21 {
                    for (a, c) in DebugCanvasView.bones {
                        strokeLine(point(Float(pts[a].x), Float(pts[a].y)), point(Float(pts[c].x), Float(pts[c].y)),
                                   width: 5, color: DebugCanvasView.dust)
                    }
                    for (a, c) in DebugCanvasView.bones {
                        strokeLine(point(Float(pts[a].x), Float(pts[a].y)), point(Float(pts[c].x), Float(pts[c].y)),
                                   width: 3, color: fingerColor(c))
                    }
                    for j in 0..<21 {
                        let p = point(Float(pts[j].x), Float(pts[j].y))
                        let r: CGFloat = j == 0 ? 4.2 : 3.2
                        drawDot(p, r: r + 1.4, color: NSColor(srgbRed: 0.17, green: 0.15, blue: 0.27, alpha: 0.85))
                        drawDot(p, r: r, color: fingerColor(j))
                    }
                }
            } else if snap.face.tracked {
                let f = snap.face
                let u0 = f.centerU - f.boxW * 0.5, u1 = f.centerU + f.boxW * 0.5
                let v0 = f.centerV - f.boxH * 0.5, v1 = f.centerV + f.boxH * 0.5
                let pa = point(u1, v0), pb = point(u0, v1)
                let box = NSRect(x: pa.x, y: pa.y, width: pb.x - pa.x, height: pb.y - pa.y)
                if headMode {
                    // Head window: face box, head centre cross and a roll-tilted axis.
                    let boxAlpha: CGFloat = 0.35
                    strokeRect(box, width: 4, color: NSColor(srgbRed: 0.17, green: 0.15, blue: 0.27, alpha: boxAlpha))
                    strokeRect(box, width: 2.2, color: DebugCanvasView.lavender)
                    let c = point(f.centerU, f.centerV)
                    let r: CGFloat = 26
                    let a = CGFloat(f.roll * Float.pi / 180)
                    let dx = cos(a) * r, dy = sin(a) * r
                    strokeLine(NSPoint(x: c.x - dx, y: c.y - dy), NSPoint(x: c.x + dx, y: c.y + dy),
                               width: 2.2, color: DebugCanvasView.coral)
                    strokeLine(NSPoint(x: c.x - dy * 0.4, y: c.y + dx * 0.4), NSPoint(x: c.x + dy * 0.4, y: c.y - dx * 0.4),
                               width: 2.2, color: DebugCanvasView.coral)
                    drawDot(c, r: 4, color: DebugCanvasView.coral)
                } else if eyeMode {
                    // Eyes window: eye contours, pupils and the gaze marker.
                    strokeRect(box, width: 4, color: NSColor(srgbRed: 0.17, green: 0.15, blue: 0.27, alpha: 0.25))
                    strokeRect(box, width: 1.8, color: NSColor(srgbRed: 0.76, green: 0.71, blue: 1.0, alpha: 0.8))
                    drawEye(in: img, cu: f.leftEyeU, cv: f.leftEyeV, w: f.leftEyeW, h: f.leftEyeH, pu: f.leftPupilU, pv: f.leftPupilV)
                    drawEye(in: img, cu: f.rightEyeU, cv: f.rightEyeV, w: f.rightEyeW, h: f.rightEyeH, pu: f.rightPupilU, pv: f.rightPupilV)
                    // Gaze marker: where the eyes look inside the image (gaze -1..1 mapped around the centre).
                    let g = point(0.5 + f.gazeX * 0.32, 0.5 - f.gazeY * 0.26)
                    drawDot(g, r: 9, color: NSColor(white: 1, alpha: 0.35))
                    strokeLine(NSPoint(x: g.x - 9, y: g.y), NSPoint(x: g.x + 9, y: g.y), width: 1.8, color: DebugCanvasView.coral)
                    strokeLine(NSPoint(x: g.x, y: g.y - 9), NSPoint(x: g.x, y: g.y + 9), width: 1.8, color: DebugCanvasView.coral)
                    drawDot(g, r: 3.2, color: DebugCanvasView.coral)
                }
            }
        }

        // Info lines under the image.
        let lineY = area.maxY + 8
        let w = b.width - pad * 2
        if handMode {
            if snap.hands.isEmpty {
                text("NO HAND IN VIEW", x: pad, y: lineY, px: 11, weight: .bold, color: DebugUI.ink, maxWidth: w)
                text("Show your right hand to the camera", x: pad, y: lineY + 17, px: 10, weight: .semibold, color: DebugUI.muted, maxWidth: w)
            } else {
                let rp = snap.right.first ?? 0
                text(String(format: "HANDS %d  ·  RIGHT %.2f  ·  FRAME %d", snap.hands.count, rp, snap.seq),
                     x: pad, y: lineY, px: 11, weight: .bold, color: DebugUI.ink, maxWidth: w)
                text("Vision hand pose over the Mac camera", x: pad, y: lineY + 17, px: 10, weight: .semibold, color: DebugUI.muted, maxWidth: w)
            }
        } else {
            let f = snap.face
            if !f.tracked {
                text("NO FACE IN VIEW", x: pad, y: lineY, px: 11, weight: .bold, color: DebugUI.ink, maxWidth: w)
                text("Face the Mac camera", x: pad, y: lineY + 17, px: 10, weight: .semibold, color: DebugUI.muted, maxWidth: w)
            } else if headMode {
                let l1 = String(format: "YAW %+.0f°  PITCH %+.0f°  ROLL %+.0f°", f.yaw, f.pitch, f.roll)
                let l2 = String(format: "GAZE %+.2f / %+.2f  ·  MOUTH %.2f", f.gazeX, f.gazeY, f.mouth)
                text(l1, x: pad, y: lineY, px: 11, weight: .bold, color: DebugUI.ink, maxWidth: w)
                text(l2, x: pad, y: lineY + 17, px: 10, weight: .semibold, color: DebugUI.muted, maxWidth: w)
            } else {
                let eyes = (f.leftOpen + f.rightOpen) * 0.5
                let l1 = String(format: "EYES L %.2f  R %.2f  ·  AVG %.2f", f.leftOpen, f.rightOpen, eyes)
                let l2 = String(format: "GAZE %+.2f / %+.2f  ·  MOUTH %.2f", f.gazeX, f.gazeY, f.mouth)
                text(l1, x: pad, y: lineY, px: 11, weight: .bold, color: DebugUI.ink, maxWidth: w)
                text(l2, x: pad, y: lineY + 17, px: 10, weight: .semibold, color: DebugUI.muted, maxWidth: w)
            }
        }
    }

    private func strokeLine(_ a: NSPoint, _ b: NSPoint, width: CGFloat, color: NSColor) {
        let p = NSBezierPath()
        p.move(to: a)
        p.line(to: b)
        p.lineWidth = width
        p.lineCapStyle = .round
        color.setStroke()
        p.stroke()
    }

    private func strokeRect(_ r: NSRect, width: CGFloat, color: NSColor) {
        let p = NSBezierPath(rect: r)
        p.lineWidth = width
        color.setStroke()
        p.stroke()
    }

    private func drawDot(_ c: NSPoint, r: CGFloat, color: NSColor) {
        color.setFill()
        NSBezierPath(ovalIn: NSRect(x: c.x - r, y: c.y - r, width: r * 2, height: r * 2)).fill()
    }

    private func drawEye(in img: NSRect, cu: Float, cv: Float, w: Float, h: Float, pu: Float, pv: Float) {
        guard w > 0, h > 0 else { return }
        let cx = img.minX + CGFloat(1 - cu) * img.width
        let cy = img.minY + CGFloat(cv) * img.height
        let hw = CGFloat(w) * img.width * 0.5, hh = CGFloat(h) * img.height * 0.5
        let rad = min(hw, hh)
        NSColor(srgbRed: 0.17, green: 0.15, blue: 0.27, alpha: 0.65).setFill()
        NSBezierPath(roundedRect: NSRect(x: cx - hw - 1.5, y: cy - hh - 1.5, width: (hw + 1.5) * 2, height: (hh + 1.5) * 2),
                     xRadius: rad + 1.5, yRadius: rad + 1.5).fill()
        NSColor(white: 1, alpha: 0.55).setFill()
        NSBezierPath(roundedRect: NSRect(x: cx - hw, y: cy - hh, width: hw * 2, height: hh * 2),
                     xRadius: rad, yRadius: rad).fill()
        let px = img.minX + CGFloat(1 - pu) * img.width
        let py = img.minY + CGFloat(pv) * img.height
        drawDot(NSPoint(x: px, y: py), r: 3.2, color: NSColor(srgbRed: 0.17, green: 0.15, blue: 0.27, alpha: 0.9))
        drawDot(NSPoint(x: px, y: py), r: 2.0, color: DebugCanvasView.sky)
    }
}

/// Listens for the game menu bar packets: "VCW1", byte window (0 hand pose, 1 head, 2 eyes), byte show (1/0).
final class DebugCommandListener {
    private var fd: Int32 = -1
    private let onCommand: (Int, Bool) -> Void

    init(port: UInt16, onCommand: @escaping (Int, Bool) -> Void) {
        self.onCommand = onCommand
        let s = socket(AF_INET, SOCK_DGRAM, 0)
        guard s >= 0 else { log("debug command socket failed"); return }
        var one: Int32 = 1
        setsockopt(s, SOL_SOCKET, SO_REUSEADDR, &one, socklen_t(MemoryLayout<Int32>.size))
        var a = sockaddr_in()
        a.sin_len = UInt8(MemoryLayout<sockaddr_in>.size)
        a.sin_family = sa_family_t(AF_INET)
        a.sin_port = port.bigEndian
        a.sin_addr.s_addr = inet_addr("127.0.0.1")
        let rc = withUnsafePointer(to: &a) { ap in
            ap.withMemoryRebound(to: sockaddr.self, capacity: 1) { bind(s, $0, socklen_t(MemoryLayout<sockaddr_in>.size)) }
        }
        if rc != 0 {
            log("debug command port udp :\(port) busy; menu bar buttons will not open windows")
            close(s)
            return
        }
        fd = s
    }

    func start() {
        guard fd >= 0 else { return }
        let t = Thread { [weak self] in
            guard let self = self else { return }
            var buf = [UInt8](repeating: 0, count: 32)
            while true {
                let n = buf.withUnsafeMutableBytes { recv(self.fd, $0.baseAddress, $0.count, 0) }
                if n < 6 { continue }
                if buf[0] == 0x56, buf[1] == 0x43, buf[2] == 0x57, buf[3] == 0x31 { // "VCW1"
                    self.onCommand(Int(buf[4]), buf[5] != 0)
                }
            }
        }
        t.name = "debug.commands"
        t.start()
    }
}

// MARK: - Face helpers (Vision face landmarks -> blink / gaze / mouth numbers)

struct EyeNumbers {
    var open: Float = 0
    var gazeX: Double = 0
    var gazeY: Double = 0
    var valid = false
    var cx: Double = 0, cy: Double = 0, w: Double = 0, h: Double = 0   // eye contour box, image px (y up)
    var px: Double = 0, py: Double = 0                              // pupil center, image px (y up)
}

func regionBox(_ region: VNFaceLandmarkRegion2D?, size: CGSize) -> (minX: CGFloat, maxX: CGFloat, minY: CGFloat, maxY: CGFloat, cx: CGFloat, cy: CGFloat, w: CGFloat, h: CGFloat)? {
    guard let region = region else { return nil }
    let pts = region.pointsInImage(imageSize: size)
    guard let first = pts.first else { return nil }
    var minX = first.x, maxX = first.x, minY = first.y, maxY = first.y
    for p in pts {
        minX = min(minX, p.x); maxX = max(maxX, p.x)
        minY = min(minY, p.y); maxY = max(maxY, p.y)
    }
    return (minX, maxX, minY, maxY, (minX + maxX) * 0.5, (minY + maxY) * 0.5, maxX - minX, maxY - minY)
}

/// Eye openness from the eye contour's height / width, gaze from the pupil position inside the eye.
/// Coordinates are in the raw (unmirrored) image: +x image right = user's LEFT. Callers negate x.
func eyeNumbers(eye: VNFaceLandmarkRegion2D?, pupil: VNFaceLandmarkRegion2D?, size: CGSize) -> EyeNumbers {
    var out = EyeNumbers()
    guard let box = regionBox(eye, size: size), box.w > 1 else { return out }
    out.valid = true
    out.cx = Double(box.cx); out.cy = Double(box.cy); out.w = Double(box.w); out.h = Double(box.h)
    out.px = out.cx; out.py = out.cy
    let aspect = Double(box.h / max(box.w, 1e-3))
    out.open = Float(max(0, min(1, (aspect - 0.10) / 0.26)))
    if let pupil = pupil {
        let pts = pupil.pointsInImage(imageSize: size)
        if !pts.isEmpty {
            var px = 0.0, py = 0.0
            for p in pts { px += Double(p.x); py += Double(p.y) }
            px /= Double(pts.count); py /= Double(pts.count)
            out.px = px; out.py = py
            out.gazeX = max(-1, min(1, (px - Double(box.cx)) / (Double(box.w) * 0.35)))
            out.gazeY = max(-1, min(1, (py - Double(box.cy)) / (Double(box.h) * 0.5 + 1e-6)))
        }
    }
    return out
}

func mouthNumber(landmarks: VNFaceLandmarks2D?, size: CGSize) -> Float {
    if let inner = regionBox(landmarks?.innerLips, size: size), inner.w > 1 {
        return Float(max(0, min(1, (Double(inner.h / inner.w) - 0.08) / 0.35)))
    }
    if let outer = regionBox(landmarks?.outerLips, size: size), outer.w > 1 {
        return Float(max(0, min(1, (Double(outer.h / outer.w) - 0.25) / 0.35)))
    }
    return 0
}

// MARK: - Simulator video source

/// Reads frames from a recorded video file instead of the camera (--video). Same code path after that:
/// Vision hand pose + face landmarks on every frame, so a clip gives a repeatable gesture test.
final class VideoSource {
    let url: URL
    let frameInterval: Double
    private(set) var width = 0
    private(set) var height = 0
    private var reader: AVAssetReader?
    private var output: AVAssetReaderTrackOutput?
    private var loops = 0

    init?(path: String, fps: Double) {
        url = URL(fileURLWithPath: path)
        guard FileManager.default.fileExists(atPath: url.path) else { return nil }
        let asset = AVURLAsset(url: url)
        guard let track = asset.tracks(withMediaType: .video).first else { return nil }
        let rate = Double(track.nominalFrameRate > 0 ? track.nominalFrameRate : 30)
        frameInterval = fps > 0 ? 1.0 / fps : 1.0 / min(rate, 30.0)
        let size = track.naturalSize.applying(track.preferredTransform)
        width = Int(abs(size.width).rounded())
        height = Int(abs(size.height).rounded())
        guard let r = try? AVAssetReader(asset: asset), let o = VideoSource.makeOutput(track: track),
              r.canAdd(o) else { return nil }
        r.add(o)
        guard r.startReading() else { return nil }
        reader = r
        output = o
    }

    private static func makeOutput(track: AVAssetTrack) -> AVAssetReaderTrackOutput? {
        let settings: [String: Any] = [kCVPixelBufferPixelFormatTypeKey as String: kCVPixelFormatType_32BGRA]
        let o = AVAssetReaderTrackOutput(track: track, outputSettings: settings)
        o.alwaysCopiesSampleData = false
        return o
    }

    /// Next frame of the file, or nil at the end.
    func next() -> CVPixelBuffer? {
        guard let reader = reader, let output = output, reader.status == .reading else { return nil }
        while reader.status == .reading {
            guard let sample = output.copyNextSampleBuffer() else { return nil }
            if let buffer = CMSampleBufferGetImageBuffer(sample) { return buffer }
        }
        return nil
    }

    /// Rewind to the first frame (for --loop).
    func restart() -> Bool {
        reader?.cancelReading()
        let asset = AVURLAsset(url: url)
        guard let track = asset.tracks(withMediaType: .video).first,
              let r = try? AVAssetReader(asset: asset), let o = VideoSource.makeOutput(track: track),
              r.canAdd(o) else { return false }
        r.add(o)
        guard r.startReading() else { return false }
        reader = r
        output = o
        loops += 1
        return true
    }
}

final class HandTracker: NSObject, AVCaptureVideoDataOutputSampleBufferDelegate {
    let options: Options
    let sender: UdpSender
    let faceSender: UdpSender
    let debugUI: DebugUI
    let ciContext = CIContext()
    var lastPreview: Double = 0
    let request = VNDetectHumanHandPoseRequest()
    let faceRequest = VNDetectFaceLandmarksRequest()
    let session = AVCaptureSession()
    let queue = DispatchQueue(label: "vision.hands.capture")
    var seq: UInt32 = 0
    var faceSeq: UInt32 = 0
    var frames = 0
    var handsSeen = 0
    var facesSeen = 0
    var lastStats = Date()
    var fov: Float = 65
    var width: UInt16 = 640
    var height: UInt16 = 480
    var video: VideoSource?

    init(options: Options, debugUI: DebugUI) {
        self.options = options
        self.debugUI = debugUI
        self.sender = UdpSender(host: options.host, port: options.port)
        self.faceSender = UdpSender(host: options.host, port: options.facePort)
        super.init()
        request.maximumHandCount = 2
        if options.fovOverride > 0 { fov = options.fovOverride }
    }

    func start() {
        if let path = options.videoPath {
            startVideo(path)
            return
        }
        switch AVCaptureDevice.authorizationStatus(for: .video) {
        case .authorized:
            startSession()
        case .notDetermined:
            log("waiting for camera permission (allow Unity Editor / CrankKnight in System Settings > Privacy & Security > Camera)...")
            AVCaptureDevice.requestAccess(for: .video) { [weak self] granted in
                if granted { self?.startSession() }
                else { log("camera access denied. Allow the Terminal / Unity Editor in System Settings > Privacy & Security > Camera.") }
            }
        default:
            log("camera access denied. Allow the Terminal / Unity Editor in System Settings > Privacy & Security > Camera.")
        }
    }

    func startSession() {
        guard let device = AVCaptureDevice.default(.builtInWideAngleCamera, for: .video, position: .unspecified)
                ?? AVCaptureDevice.default(for: .video) else {
            log("no camera found.")
            return
        }
        do {
            let input = try AVCaptureDeviceInput(device: device)
            session.beginConfiguration()
            session.sessionPreset = .vga640x480
            if session.canAddInput(input) { session.addInput(input) }
            let output = AVCaptureVideoDataOutput()
            output.alwaysDiscardsLateVideoFrames = true
            output.videoSettings = [kCVPixelBufferPixelFormatTypeKey as String: kCVPixelFormatType_32BGRA]
            output.setSampleBufferDelegate(self, queue: queue)
            if session.canAddOutput(output) { session.addOutput(output) }
            session.commitConfiguration()
            DispatchQueue.global(qos: .userInitiated).async { [weak self] in
                self?.session.startRunning()
            }
            log("\(device.localizedName) \(Int(fov)) deg -> Apple Vision hands udp://\(options.host):\(options.port)" +
                (options.faces ? " + face/head/eyes udp://\(options.host):\(options.facePort)" : "") +
                " + debug windows (menu udp :\(options.debugPort))" +
                (options.mirrored ? " (mirrored)" : ""))
        } catch {
            log("camera start failed: \(error.localizedDescription)")
        }
    }

    // ---------- simulator (video file) ----------

    private func startVideo(_ path: String) {
        guard let source = VideoSource(path: path, fps: options.videoFPS) else {
            log("simulator: cannot read video \"\(path)\" (use an .mp4 / .mov H.264 file).")
            return
        }
        video = source
        width = UInt16(clamping: source.width)
        height = UInt16(clamping: source.height)
        // The clip is the simulator view: open the debug windows so the tracking is visible.
        debugUI.setVisible(0, true)
        if options.faces {
            debugUI.setVisible(1, true)
            debugUI.setVisible(2, true)
        }
        log("SIMULATOR \"\(source.url.lastPathComponent)\" \(source.width)x\(source.height) @ \(String(format: "%.0f", 1 / source.frameInterval)) fps" +
            " -> hands udp://\(options.host):\(options.port)" +
            (options.faces ? " + face udp://\(options.host):\(options.facePort)" : "") +
            (options.loop ? " (loop)" : ""))
        let t = Thread { [weak self] in self?.videoLoop() }
        t.name = "simulator.video"
        t.start()
    }

    private func videoLoop() {
        guard let source = video else { return }
        while true {
            let begin = CACurrentMediaTime()
            if let buffer = source.next() {
                processFrame(buffer)
            } else {
                if options.loop, source.restart() {
                    log("simulator: video restarts")
                    continue
                }
                log("simulator: video finished.")
                return
            }
            let wait = source.frameInterval - (CACurrentMediaTime() - begin)
            if wait > 0 { Thread.sleep(forTimeInterval: wait) }
        }
    }

    func captureOutput(_ output: AVCaptureOutput, didOutput sampleBuffer: CMSampleBuffer, from connection: AVCaptureConnection) {
        guard let pixelBuffer = CMSampleBufferGetImageBuffer(sampleBuffer) else { return }
        processFrame(pixelBuffer)
    }

    private func processFrame(_ pixelBuffer: CVPixelBuffer) {
        let w = UInt16(CVPixelBufferGetWidth(pixelBuffer))
        let h = UInt16(CVPixelBufferGetHeight(pixelBuffer))
        width = w
        height = h
        let captureTime = CACurrentMediaTime()
        let handler = VNImageRequestHandler(cvPixelBuffer: pixelBuffer, orientation: .up, options: [:])
        var requests: [VNRequest] = [request]
        if options.faces { requests.append(faceRequest) }
        do {
            try handler.perform(requests)
        } catch {
            return
        }
        let observations = request.results ?? []
        frames += 1
        handsSeen += observations.count
        sendHands(observations, at: captureTime)
        var debugFace = DebugFace()
        if options.faces {
            let faces = faceRequest.results ?? []
            facesSeen += faces.count
            sendFaces(faces, at: captureTime, debugFace: &debugFace)
            debugUI.pushFace(debugFace)
        }
        if captureTime - lastPreview >= 0.1 && debugUI.wantsFrame {
            lastPreview = captureTime
            if let cg = previewImage(pixelBuffer) { debugUI.pushFrame(cg) }
        }
        logStats()
    }

    func sendHands(_ observations: [VNHumanHandPoseObservation], at captureTime: Double) {
        let aspect = Float(width) / Float(max(height, 1))
        let fx = 0.5 / tan(max(fov, 10) * 0.5 * .pi / 180)
        let fy = fx * aspect

        var packet = Data()
        appendLE(&packet, UInt32(0x31425348))   // "HSB1" little endian
        appendLE(&packet, seq)
        appendLE(&packet, captureTime)
        appendLE(&packet, width)
        appendLE(&packet, height)
        appendLE(&packet, fov)

        var hands: [[Int: (u: Float, v: Float, conf: Float)]] = []
        var rightProbs: [Float] = []
        for obs in observations {
            var pts = [Int: (u: Float, v: Float, conf: Float)]()
            for (name, idx) in jointIndex {
                guard let p = try? obs.recognizedPoint(name), p.confidence >= minJointConfidence else { continue }
                var u = Float(p.location.x)
                let v = Float(1.0 - p.location.y)
                if options.mirrored { u = 1.0 - u }
                pts[idx] = (u, v, p.confidence)
            }
            // Fill missing joints from their nearest known neighbour so all 21 are present.
            if pts.isEmpty { continue }
            for i in 0..<21 where pts[i] == nil {
                let nearest = pts.keys.min { abs($0 - i) < abs($1 - i) }!
                pts[i] = pts[nearest]
            }
            hands.append(pts)
            let p: Float = (obs.chirality == .right) ? 1.0 : 0.0
            rightProbs.append(options.flipHandedness ? 1.0 - p : p)
        }

        let count = UInt8(min(hands.count, 2))
        appendLE(&packet, count)
        for i in 0..<Int(count) {
            let pts = hands[i]
            var u0: Float = 0, v0: Float = 0
            for j in [0, 5, 9, 17] {   // wrist, index MCP, middle MCP, little MCP (palm center, MediaPipe convention)
                u0 += pts[j]!.u; v0 += pts[j]!.v
            }
            u0 *= 0.25; v0 *= 0.25
            let mcp = pts[9]!
            let dx = mcp.u - pts[0]!.u
            let dy = (mcp.v - pts[0]!.v) / aspect
            let palmSize = max(sqrt(dx * dx + dy * dy), 1e-4)
            let depth = max(0.15, min(1.5, fx * Float(palmLengthMeters) / palmSize))

            appendLE(&packet, Float(1.0))          // presence (Vision only returns real hands)
            appendLE(&packet, rightProbs[i])
            for j in 0..<21 {
                let p = pts[j]!
                appendLE(&packet, p.u)
                appendLE(&packet, p.v)
            }
            for j in 0..<21 {
                let p = pts[j]!
                appendLE(&packet, (p.u - u0) * depth / fx)
                appendLE(&packet, (p.v - v0) * depth / fy)
                appendLE(&packet, Float(0))   // must be Float: a bare 0 is an 8-byte Int and shifts every later joint
            }
        }
        // Debug HAND TRACKING window gets the same joints (normalized u, v) as the packet.
        var debugHands: [[CGPoint]] = []
        for h in hands.prefix(2) {
            var arr: [CGPoint] = []
            arr.reserveCapacity(21)
            for j in 0..<21 {
                let p = h[j]!
                arr.append(CGPoint(x: CGFloat(p.u), y: CGFloat(p.v)))
            }
            debugHands.append(arr)
        }
        debugUI.pushHands(debugHands, right: Array(rightProbs.prefix(2)), seq: seq)
        sender.send(packet)
        seq &+= 1
    }

    func sendFaces(_ observations: [VNFaceObservation], at captureTime: Double, debugFace: inout DebugFace) {
        let imgSize = CGSize(width: CGFloat(width), height: CGFloat(height))
        var packet = Data()
        appendLE(&packet, UInt32(0x31465348))   // "HSF1" little endian
        appendLE(&packet, faceSeq)
        appendLE(&packet, captureTime)
        appendLE(&packet, width)
        appendLE(&packet, height)
        appendLE(&packet, fov)

        let count = UInt8(min(observations.count, 2))
        appendLE(&packet, count)
        for i in 0..<Int(count) {
            let obs = observations[i]
            let lm = obs.landmarks
            let left = eyeNumbers(eye: lm?.leftEye, pupil: lm?.leftPupil, size: imgSize)
            let right = eyeNumbers(eye: lm?.rightEye, pupil: lm?.rightPupil, size: imgSize)

            // Vision: +yaw = counterclockwise = nose toward image right = user's LEFT (unmirrored camera).
            // +pitch = head down; +roll = counterclockwise in the image = tilt to user's LEFT.
            let yawDeg = Float((obs.yaw?.doubleValue ?? 0) * 180 / .pi)
            let pitchDeg = Float((obs.pitch?.doubleValue ?? 0) * 180 / .pi)
            let rollDeg = Float((obs.roll?.doubleValue ?? 0) * 180 / .pi)
            let gazeX = Float(-(Double(left.gazeX) + Double(right.gazeX)) * 0.5)
            let gazeY = Float((Double(left.gazeY) + Double(right.gazeY)) * 0.5)
            let box = obs.boundingBox
            let centerU = Float(box.midX)
            let centerV = Float(1.0 - box.midY)

            appendLE(&packet, Float(1.0))                 // presence
            appendLE(&packet, -yawDeg)                    // user frame: + = head turned to user's right
            appendLE(&packet, -pitchDeg)                  // + = looking up
            appendLE(&packet, -rollDeg)                   // + = tilting to user's right
            appendLE(&packet, left.open)                  // left eye open 0..1
            appendLE(&packet, right.open)                 // right eye open 0..1
            appendLE(&packet, mouthNumber(landmarks: lm, size: imgSize))
            appendLE(&packet, gazeX)                      // + = looking to user's right
            appendLE(&packet, gazeY)                      // + = looking up
            appendLE(&packet, centerU)
            appendLE(&packet, centerV)
            appendLE(&packet, Float(box.height))
            appendLE(&packet, Float(box.width))
            let iw = Double(max(width, 1)), ih = Double(max(height, 1))
            func nu(_ x: Double) -> Float { Float(x / iw) }
            func nv(_ y: Double) -> Float { Float(1.0 - y / ih) }
            if i == 0 {
                // Same numbers as the packet, for the HEAD and EYES windows.
                debugFace.tracked = true
                debugFace.yaw = -yawDeg
                debugFace.pitch = -pitchDeg
                debugFace.roll = -rollDeg
                debugFace.gazeX = gazeX
                debugFace.gazeY = gazeY
                debugFace.leftOpen = left.open
                debugFace.rightOpen = right.open
                debugFace.mouth = mouthNumber(landmarks: lm, size: imgSize)
                debugFace.centerU = centerU
                debugFace.centerV = centerV
                debugFace.boxW = Float(box.width)
                debugFace.boxH = Float(box.height)
                debugFace.leftEyeU = nu(left.cx); debugFace.leftEyeV = nv(left.cy)
                debugFace.leftEyeW = Float(left.w / iw); debugFace.leftEyeH = Float(left.h / ih)
                debugFace.leftPupilU = nu(left.px); debugFace.leftPupilV = nv(left.py)
                debugFace.rightEyeU = nu(right.cx); debugFace.rightEyeV = nv(right.cy)
                debugFace.rightEyeW = Float(right.w / iw); debugFace.rightEyeH = Float(right.h / ih)
                debugFace.rightPupilU = nu(right.px); debugFace.rightPupilV = nv(right.py)
            }
            // Eye contours + pupils (for the debug webcam view).
            appendLE(&packet, nu(left.cx)); appendLE(&packet, nv(left.cy))
            appendLE(&packet, Float(left.w / iw)); appendLE(&packet, Float(left.h / ih))
            appendLE(&packet, nu(left.px)); appendLE(&packet, nv(left.py))
            appendLE(&packet, nu(right.cx)); appendLE(&packet, nv(right.cy))
            appendLE(&packet, Float(right.w / iw)); appendLE(&packet, Float(right.h / ih))
            appendLE(&packet, nu(right.px)); appendLE(&packet, nv(right.py))
            appendLE(&packet, Float(0)); appendLE(&packet, Float(0)); appendLE(&packet, Float(0)) // reserved
        }
        faceSender.send(packet)
        faceSeq &+= 1
    }

    /// Low-res camera image for the debug windows (about 10 fps, 480 px wide).
    func previewImage(_ pixelBuffer: CVPixelBuffer) -> CGImage? {
        let sw = CGFloat(CVPixelBufferGetWidth(pixelBuffer))
        let scale = min(1.0, 480.0 / max(sw, 1.0))
        let ci = CIImage(cvPixelBuffer: pixelBuffer).transformed(by: CGAffineTransform(scaleX: scale, y: scale))
        return ciContext.createCGImage(ci, from: ci.extent)
    }

    func logStats() {
        let now = Date()
        let span = now.timeIntervalSince(lastStats)
        if span < 3.0 { return }
        let fps = Double(frames) / span
        log(String(format: "%@ %.0f fps, hands seen %d, faces seen %d per 3s  (%dx%d, fov %.0f)",
                   video != nil ? "simulator" : "camera", fps, handsSeen, facesSeen, Int(width), Int(height), fov))
        frames = 0
        handsSeen = 0
        facesSeen = 0
        lastStats = now
    }
}

let opts = parseOptions()
let debugUI = DebugUI()
debugUI.setupWindows()
if opts.showDebug {
    debugUI.setVisible(0, true)
    debugUI.setVisible(1, true)
    debugUI.setVisible(2, true)
}
let tracker = HandTracker(options: opts, debugUI: debugUI)
let listener = DebugCommandListener(port: opts.debugPort) { idx, show in debugUI.setVisible(idx, show) }
listener.start()
tracker.start()
// Stop cleanly on SIGINT / SIGTERM so the camera is released.
signal(SIGINT) { _ in exit(0) }
signal(SIGTERM) { _ in exit(0) }
// AppKit run loop: keeps the debug windows alive and dispatches main-queue redraws.
NSApplication.shared.run()
