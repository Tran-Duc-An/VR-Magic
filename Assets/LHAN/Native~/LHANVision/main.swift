import AppKit
import AVFoundation
import CoreImage
import CoreMedia
import CoreVideo
import Foundation
import ImageIO
import Vision

private let jointNames: [VNHumanHandPoseObservation.JointName] = [
    .wrist, .thumbCMC, .thumbMP, .thumbIP, .thumbTip,
    .indexMCP, .indexPIP, .indexDIP, .indexTip,
    .middleMCP, .middlePIP, .middleDIP, .middleTip,
    .ringMCP, .ringPIP, .ringDIP, .ringTip,
    .littleMCP, .littlePIP, .littleDIP, .littleTip
]

private struct Options {
    var dataPort: UInt16 = 5070
    var controlPort: UInt16 = 5071
    var previewPort: UInt16 = 5072
    var videoPath: String?
    var loop = false
}

private func readOptions() -> Options {
    var result = Options()
    var args = Array(CommandLine.arguments.dropFirst()).makeIterator()
    while let arg = args.next() {
        switch arg {
        case "--port": if let value = args.next(), let port = UInt16(value) { result.dataPort = port }
        case "--control": if let value = args.next(), let port = UInt16(value) { result.controlPort = port }
        case "--preview": if let value = args.next(), let port = UInt16(value) { result.previewPort = port }
        case "--video": result.videoPath = args.next()
        case "--loop": result.loop = true
        default: break
        }
    }
    return result
}

private final class VisionBridge: NSObject, AVCaptureVideoDataOutputSampleBufferDelegate {
    private let options: Options
    private let ciContext = CIContext(options: [.useSoftwareRenderer: false])
    private let captureQueue = DispatchQueue(label: "lhan.vision.capture")
    private let controlQueue = DispatchQueue(label: "lhan.vision.control")
    private let timerQueue = DispatchQueue(label: "lhan.vision.video")
    private var dataSocket: Int32 = -1
    private var controlSocket: Int32 = -1
    private var previewSocket: Int32 = -1
    private var controlSource: DispatchSourceRead?
    private var videoTimer: DispatchSourceTimer?
    private var session: AVCaptureSession?
    private var player: AVPlayer?
    private var videoOutput: AVPlayerItemVideoOutput?
    private var videoURL: URL?
    private var loopVideo = false
    private var sequence: UInt32 = 0
    private var lastPing = ProcessInfo.processInfo.systemUptime
    private var lastStatus = 0.0
    private var lastPreview = 0.0
    private var lastFrame = 0.0
    private var processedFPS = 0.0
    private var modeVideo = false
    private var isPlaying = true
    private var errorText = ""
    private var frameSize = CGSize(width: 1280, height: 720)

    init(options: Options) {
        self.options = options
        super.init()
        loopVideo = options.loop
    }

    func run() throws {
        dataSocket = socket(AF_INET, SOCK_DGRAM, IPPROTO_UDP)
        controlSocket = socket(AF_INET, SOCK_DGRAM, IPPROTO_UDP)
        previewSocket = socket(AF_INET, SOCK_DGRAM, IPPROTO_UDP)
        guard dataSocket >= 0, controlSocket >= 0, previewSocket >= 0 else {
            throw NSError(domain: "LHANVision", code: 1, userInfo: [NSLocalizedDescriptionKey: "Unable to open UDP sockets."])
        }
        // macOS refuses datagrams above 9216 bytes unless the send buffer is larger.
        var previewBuffer: Int32 = 65_535
        setsockopt(previewSocket, SOL_SOCKET, SO_SNDBUF, &previewBuffer, socklen_t(MemoryLayout<Int32>.size))
        var address = sockaddr_in()
        address.sin_family = sa_family_t(AF_INET)
        address.sin_port = options.controlPort.bigEndian
        // NFR-SEC-03: the control port accepts traffic from this machine only.
        address.sin_addr = in_addr(s_addr: in_addr_t(INADDR_LOOPBACK.bigEndian))
        let bindResult = withUnsafePointer(to: &address) {
            $0.withMemoryRebound(to: sockaddr.self, capacity: 1) {
                Darwin.bind(controlSocket, $0, socklen_t(MemoryLayout<sockaddr_in>.size))
            }
        }
        guard bindResult == 0 else {
            throw NSError(domain: "LHANVision", code: 2, userInfo: [NSLocalizedDescriptionKey: "Unable to bind the control port."])
        }
        startControlReceiver()
        if let path = options.videoPath {
            openVideo(path)
        } else {
            startCamera()
        }
        sendStatus()
        RunLoop.current.run()
    }

    private func startControlReceiver() {
        let source = DispatchSource.makeReadSource(fileDescriptor: controlSocket, queue: controlQueue)
        source.setEventHandler { [weak self] in self?.receiveControl() }
        source.resume()
        controlSource = source
        let watchdog = DispatchSource.makeTimerSource(queue: controlQueue)
        watchdog.schedule(deadline: .now() + 1, repeating: 1)
        watchdog.setEventHandler { [weak self] in
            guard let self else { return }
            if ProcessInfo.processInfo.systemUptime - self.lastPing >= 10 { exit(0) }
            self.maybeSendStatus()
        }
        watchdog.resume()
    }

    private func receiveControl() {
        var bytes = [UInt8](repeating: 0, count: 65536)
        var client = sockaddr_in()
        var clientLength = socklen_t(MemoryLayout<sockaddr_in>.size)
        let count = withUnsafeMutablePointer(to: &client) {
            $0.withMemoryRebound(to: sockaddr.self, capacity: 1) {
                recvfrom(controlSocket, &bytes, bytes.count, 0, $0, &clientLength)
            }
        }
        guard count >= 5, String(bytes: bytes[0..<4], encoding: .ascii) == "LHC1" else { return }
        let command = bytes[4]
        if command == 9 { lastPing = ProcessInfo.processInfo.systemUptime }
        switch command {
        case 1: player?.play(); isPlaying = true
        case 2: player?.pause(); isPlaying = false
        case 3:
            if count >= 9, let player, let item = player.currentItem {
                let seconds = bytes.readFloatLE(at: 5)
                player.seek(to: CMTime(seconds: max(0, Double(seconds)), preferredTimescale: 600))
                isPlaying = true
                player.play()
                _ = item
            }
        case 4:
            if count >= 6 { loopVideo = bytes[5] != 0 }
        case 5:
            if count >= 9, let player {
                let rate = min(2, max(0.25, bytes.readFloatLE(at: 5)))
                player.rate = rate
            }
        case 6:
            if count >= 7 {
                let length = Int(bytes.readUInt16LE(at: 5))
                if count >= 7 + length, let path = String(bytes: bytes[7..<(7 + length)], encoding: .utf8) { openVideo(path) }
            }
        case 7: startCamera()
        case 8: exit(0)
        case 10:
            if count >= 6, let player { player.seek(to: player.currentTime() + CMTime(seconds: Double(Int8(bitPattern: bytes[5])) / 30.0, preferredTimescale: 600)) }
        default: break
        }
        sendStatus(to: client)
    }

    private func startCamera() {
        stopVideo()
        modeVideo = false
        let capture = AVCaptureSession()
        capture.sessionPreset = .hd1280x720
        let discovery = AVCaptureDevice.DiscoverySession(
            deviceTypes: [.builtInWideAngleCamera], mediaType: .video, position: .front)
        let device = discovery.devices.first ?? AVCaptureDevice.default(for: .video)
        guard let device, let input = try? AVCaptureDeviceInput(device: device), capture.canAddInput(input) else {
            errorText = "No camera available."
            sendStatus()
            return
        }
        capture.addInput(input)
        let output = AVCaptureVideoDataOutput()
        output.videoSettings = [kCVPixelBufferPixelFormatTypeKey as String: kCVPixelFormatType_32BGRA]
        output.alwaysDiscardsLateVideoFrames = true
        output.setSampleBufferDelegate(self, queue: captureQueue)
        guard capture.canAddOutput(output) else { errorText = "Camera output unavailable."; return }
        capture.addOutput(output)
        session?.stopRunning()
        session = capture
        capture.startRunning()
        errorText = ""
        isPlaying = true
        sendStatus()
    }

    private func openVideo(_ path: String) {
        guard FileManager.default.fileExists(atPath: path) else {
            errorText = "Video not found: \(path)"
            sendStatus()
            return
        }
        session?.stopRunning()
        session = nil
        stopVideo()
        modeVideo = true
        videoURL = URL(fileURLWithPath: path)
        let item = AVPlayerItem(url: videoURL!)
        let output = AVPlayerItemVideoOutput(pixelBufferAttributes: [
            kCVPixelBufferPixelFormatTypeKey as String: kCVPixelFormatType_32BGRA
        ])
        item.add(output)
        videoOutput = output
        let nextPlayer = AVPlayer(playerItem: item)
        player = nextPlayer
        isPlaying = true
        errorText = ""
        nextPlayer.play()
        let timer = DispatchSource.makeTimerSource(queue: timerQueue)
        timer.schedule(deadline: .now(), repeating: .milliseconds(33), leeway: .milliseconds(2))
        timer.setEventHandler { [weak self] in self?.pullVideoFrame() }
        timer.resume()
        videoTimer = timer
        NotificationCenter.default.addObserver(self, selector: #selector(videoEnded), name: .AVPlayerItemDidPlayToEndTime, object: item)
        sendStatus()
    }

    private func stopVideo() {
        videoTimer?.cancel()
        videoTimer = nil
        player?.pause()
        player = nil
        videoOutput = nil
        if let url = videoURL {
            NotificationCenter.default.removeObserver(self, name: .AVPlayerItemDidPlayToEndTime, object: nil)
            _ = url
        }
    }

    @objc private func videoEnded() {
        guard loopVideo, let player else { isPlaying = false; sendStatus(); return }
        player.seek(to: .zero)
        player.play()
        isPlaying = true
    }

    private func pullVideoFrame() {
        guard modeVideo, let output = videoOutput, let player, isPlaying else { return }
        let time = player.currentTime()
        guard output.hasNewPixelBuffer(forItemTime: time),
              let buffer = output.copyPixelBuffer(forItemTime: time, itemTimeForDisplay: nil) else { return }
        process(buffer, videoTime: Float(CMTimeGetSeconds(time)))
    }

    func captureOutput(_ output: AVCaptureOutput, didOutput sampleBuffer: CMSampleBuffer, from connection: AVCaptureConnection) {
        guard let buffer = CMSampleBufferGetImageBuffer(sampleBuffer) else { return }
        process(buffer, videoTime: -1)
    }

    private func process(_ buffer: CVPixelBuffer, videoTime: Float) {
        let now = ProcessInfo.processInfo.systemUptime
        if now - lastFrame < 1.0 / 30.0 { return }
        lastFrame = now
        frameSize = CGSize(width: CVPixelBufferGetWidth(buffer), height: CVPixelBufferGetHeight(buffer))
        let handsRequest = VNDetectHumanHandPoseRequest()
        handsRequest.maximumHandCount = 2
        handsRequest.revision = VNDetectHumanHandPoseRequestRevision1
        let faceRequest = VNDetectFaceLandmarksRequest()
        do {
            let handler = VNImageRequestHandler(cvPixelBuffer: buffer, orientation: .up)
            // Landmarks alone give the head angles in steps of 30 to 45 degrees; revision 3 rectangles measure them.
            let angleRequest = VNDetectFaceRectanglesRequest()
            if #available(macOS 12.0, *) { angleRequest.revision = VNDetectFaceRectanglesRequestRevision3 }
            try handler.perform([handsRequest, angleRequest])
            let nearest = angleRequest.results?.max { $0.boundingBox.width < $1.boundingBox.width }
            if let nearest {
                faceRequest.inputFaceObservations = [nearest]
                try handler.perform([faceRequest])
            }
            sequence &+= 1
            var packet = Data()
            packet.append(contentsOf: "LHT1".utf8)
            packet.appendLE(UInt8(1))
            let face = nearest == nil ? nil : faceRequest.results?.first
            let flags: UInt8 = (face == nil ? 0 : 1) | (modeVideo ? 2 : 0)
            packet.appendLE(flags)
            packet.appendLE(sequence)
            packet.appendLE(now)
            packet.appendLE(videoTime)
            packet.appendLE(UInt16(frameSize.width))
            packet.appendLE(UInt16(frameSize.height))
            // Player's view: + is turned right, looking up, tilted right. Vision's yaw and pitch run the other way.
            packet.appendLE(-Float(nearest?.yaw?.floatValue ?? 0) * 180 / .pi)
            packet.appendLE(-headPitch(nearest))
            packet.appendLE(Float(nearest?.roll?.floatValue ?? 0) * 180 / .pi)
            let box = face?.boundingBox ?? .zero
            packet.appendLE(Float(box.origin.x)); packet.appendLE(Float(box.origin.y))
            packet.appendLE(Float(box.width)); packet.appendLE(Float(box.height))
            packet.appendLE(Float(face?.confidence ?? 0))
            let eye = face.flatMap { eyeData($0.landmarks) }
            packet.appendLE(eye?.leftOpen ?? 1)
            packet.appendLE(eye?.rightOpen ?? 1)
            packet.appendLE(eye?.gazeX ?? 0)
            packet.appendLE(eye?.gazeY ?? 0)
            packet.appendLE(eye?.mouth ?? 0)
            let observations = handsRequest.results ?? []
            packet.appendLE(UInt8(min(2, observations.count)))
            for hand in observations.prefix(2) {
                let points = try hand.recognizedPoints(.all)
                let chirality: UInt8 = hand.chirality == .left ? 1 : hand.chirality == .right ? 2 : 0
                packet.appendLE(chirality)
                packet.appendLE(Float(hand.confidence))
                for name in jointNames {
                    if let point = points[name] {
                        packet.appendLE(Float(point.location.x))
                        packet.appendLE(Float(point.location.y))
                        packet.appendLE(Float(point.confidence))
                    } else {
                        packet.appendLE(Float(0)); packet.appendLE(Float(0)); packet.appendLE(Float(0))
                    }
                }
            }
            send(packet, socket: dataSocket, port: options.dataPort)
            processedFPS = processedFPS == 0 ? 30 : processedFPS * 0.9 + 3.0
            if now - lastPreview >= 0.06 { sendPreview(buffer, videoTime: videoTime); lastPreview = now }
            maybeSendStatus()
        } catch {
            errorText = error.localizedDescription
        }
    }

    private func headPitch(_ face: VNFaceObservation?) -> Float {
        if #available(macOS 12.0, *) { return (face?.pitch?.floatValue ?? 0) * 180 / .pi }
        return 0
    }

    private func eyeData(_ landmarks: VNFaceLandmarks2D?) -> (leftOpen: Float, rightOpen: Float, gazeX: Float, gazeY: Float, mouth: Float)? {
        guard let landmarks else { return nil }
        func openness(_ eye: VNFaceLandmarkRegion2D?) -> Float {
            guard let points = eye?.normalizedPoints, points.count > 2 else { return 1 }
            let xs = points.map(\.x), ys = points.map(\.y)
            let width = max(0.0001, (xs.max() ?? 0) - (xs.min() ?? 0))
            let height = (ys.max() ?? 0) - (ys.min() ?? 0)
            return Float(max(0, min(1, (height / width - CGFloat(0.12)) / CGFloat(0.16))))
        }
        func gaze(_ eye: VNFaceLandmarkRegion2D?, _ pupil: VNFaceLandmarkRegion2D?) -> CGPoint {
            guard let points = eye?.normalizedPoints, !points.isEmpty, let pupilPoint = pupil?.normalizedPoints.first else { return .zero }
            let minX = points.map(\.x).min() ?? 0, maxX = points.map(\.x).max() ?? 1
            let minY = points.map(\.y).min() ?? 0, maxY = points.map(\.y).max() ?? 1
            return CGPoint(x: max(-1, min(1, (pupilPoint.x - (minX + maxX) / 2) / max(0.0001, (maxX - minX) / 2))),
                           y: max(-1, min(1, (pupilPoint.y - (minY + maxY) / 2) / max(0.0001, (maxY - minY) / 2))))
        }
        let left = gaze(landmarks.leftEye, landmarks.leftPupil)
        let right = gaze(landmarks.rightEye, landmarks.rightPupil)
        let lips = landmarks.innerLips?.normalizedPoints ?? []
        let mouthWidth = max(0.0001, (lips.map(\.x).max() ?? 0) - (lips.map(\.x).min() ?? 0))
        let mouthGap = max(0, (lips.map(\.y).max() ?? 0) - (lips.map(\.y).min() ?? 0))
        return (openness(landmarks.leftEye), openness(landmarks.rightEye),
                max(-1, min(1, -(Float(left.x + right.x) / 2))),
                max(-1, min(1, Float(left.y + right.y) / 2)),
                max(0, min(1, Float(mouthGap / mouthWidth / 0.35))))
    }

    private func sendPreview(_ buffer: CVPixelBuffer, videoTime: Float) {
        let image = CIImage(cvPixelBuffer: buffer)
        let scale = min(640 / image.extent.width, 360 / image.extent.height)
        let scaled = image.transformed(by: CGAffineTransform(scaleX: scale, y: scale))
        guard let cgImage = ciContext.createCGImage(scaled, from: scaled.extent) else { return }
        let data = NSMutableData()
        guard let destination = CGImageDestinationCreateWithData(data, "public.jpeg" as CFString, 1, nil) else { return }
        CGImageDestinationAddImage(destination, cgImage, [kCGImageDestinationLossyCompressionQuality: 0.5] as CFDictionary)
        guard CGImageDestinationFinalize(destination), data.length < 59_000 else { return }
        var packet = Data("LHP1".utf8)
        packet.appendLE(sequence)
        packet.appendLE(videoTime)
        packet.append(data as Data)
        send(packet, socket: previewSocket, port: options.previewPort)
    }

    private func maybeSendStatus() {
        let now = ProcessInfo.processInfo.systemUptime
        if now - lastStatus >= 0.5 { sendStatus(); lastStatus = now }
    }

    private func sendStatus(to client: sockaddr_in? = nil) {
        var packet = Data("LHS1".utf8)
        packet.appendLE(UInt8(modeVideo ? 1 : 0))
        packet.appendLE(UInt8(isPlaying ? 1 : 0))
        packet.appendLE(UInt8(loopVideo ? 1 : 0))
        packet.appendLE(Float(player?.currentItem?.duration.seconds.isFinite == true ? player!.currentItem!.duration.seconds : 0))
        packet.appendLE(Float(player?.currentTime().seconds ?? -1))
        packet.appendLE(Float(player?.rate ?? 1))
        packet.appendLE(Float(processedFPS))
        packet.appendStringLE(videoURL?.path ?? "")
        packet.appendStringLE(errorText)
        if let client {
            var mutable = client
            packet.withUnsafeBytes { bytes in
                withUnsafePointer(to: &mutable) {
                    $0.withMemoryRebound(to: sockaddr.self, capacity: 1) {
                        _ = sendto(controlSocket, bytes.baseAddress, bytes.count, 0, $0, socklen_t(MemoryLayout<sockaddr_in>.size))
                    }
                }
            }
        } else {
            send(packet, socket: dataSocket, port: options.dataPort)
        }
    }

    private func send(_ data: Data, socket: Int32, port: UInt16) {
        var address = sockaddr_in()
        address.sin_family = sa_family_t(AF_INET)
        address.sin_port = port.bigEndian
        address.sin_addr = in_addr(s_addr: in_addr_t(INADDR_LOOPBACK.bigEndian))
        data.withUnsafeBytes { bytes in
            withUnsafePointer(to: &address) {
                $0.withMemoryRebound(to: sockaddr.self, capacity: 1) {
                    _ = sendto(socket, bytes.baseAddress, bytes.count, 0, $0, socklen_t(MemoryLayout<sockaddr_in>.size))
                }
            }
        }
    }
}

private extension Data {
    mutating func appendLE<T: FixedWidthInteger>(_ value: T) {
        var littleEndian = value.littleEndian
        Swift.withUnsafeBytes(of: &littleEndian) { append(contentsOf: $0) }
    }
    mutating func appendLE(_ value: Float) { appendLE(value.bitPattern) }
    mutating func appendLE(_ value: Double) { appendLE(value.bitPattern) }
    mutating func appendStringLE(_ value: String) {
        let bytes = Data(value.utf8)
        appendLE(UInt16(bytes.count))
        append(bytes)
    }
}

private extension Array where Element == UInt8 {
    func readUInt16LE(at offset: Int) -> UInt16 { UInt16(self[offset]) | UInt16(self[offset + 1]) << 8 }
    func readFloatLE(at offset: Int) -> Float {
        let bits = UInt32(self[offset]) | UInt32(self[offset + 1]) << 8 | UInt32(self[offset + 2]) << 16 | UInt32(self[offset + 3]) << 24
        return Float(bitPattern: bits)
    }
}

private let options = readOptions()
do {
    try VisionBridge(options: options).run()
} catch {
    fputs("lhan-vision: \(error.localizedDescription)\n", stderr)
    exit(1)
}
