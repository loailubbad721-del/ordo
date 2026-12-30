import AVFoundation
import Speech

/// صندوق آمن بين خيط الصوت والواجهة
private final class Feed: @unchecked Sendable {
    private let lock = NSLock()
    private var request: SFSpeechAudioBufferRecognitionRequest?
    func set(_ r: SFSpeechAudioBufferRecognitionRequest?) { lock.withLock { request = r } }
    func add(_ b: AVAudioPCMBuffer) { lock.withLock { request?.append(b) } }
}

/// المايك بيضل شغّال طول الجلسة، وكل جملة إلها طلب تعرّف جديد. هيك iOS بيخلي ORDO يسمع وهو بالخلفية
@MainActor final class Ear {
    var onText: (String, Bool) -> Void = { _, _ in }
    var onTrouble: (String) -> Void = { _ in }
    var hints: [String] = []
    private(set) var running = false

    private let engine = AVAudioEngine()
    private let feed = Feed()
    private let recognizer = SFSpeechRecognizer(locale: Locale(identifier: "ar-SA"))
    private var task: SFSpeechRecognitionTask?
    private var turn = 0, failures = 0, turnStart = Date()

    static func allowed() async -> Bool {
        let speech = await withCheckedContinuation { c in SFSpeechRecognizer.requestAuthorization { c.resume(returning: $0 == .authorized) } }
        guard speech else { return false }
        return await AVAudioApplication.requestRecordPermission()
    }

    func start() throws {
        guard !running else { return }
        let session = AVAudioSession.sharedInstance()
        try session.setCategory(.playAndRecord, mode: .default, options: [.defaultToSpeaker, .allowBluetoothHFP, .mixWithOthers])
        try session.setActive(true)
        try Self.connect(engine, feed)
        running = true; failures = 0
        listen()
    }

    // خارج MainActor: iOS بينادي هاد البلوك من خيط الصوت
    private nonisolated static func connect(_ engine: AVAudioEngine, _ feed: Feed) throws {
        let input = engine.inputNode, format = input.outputFormat(forBus: 0)
        guard format.sampleRate > 0, format.channelCount > 0 else { throw NSError(domain: "ordo", code: 1) }
        input.removeTap(onBus: 0)
        input.installTap(onBus: 0, bufferSize: 1024, format: format) { buffer, _ in feed.add(buffer) }
        engine.prepare()
        try engine.start()
    }

    func listen() {
        guard running else { return }
        pause()
        guard let recognizer, recognizer.isAvailable else { return onTrouble("التعرّف على الصوت العربي مش متاح هلأ.") }
        let r = SFSpeechAudioBufferRecognitionRequest()
        r.shouldReportPartialResults = true
        r.requiresOnDeviceRecognition = recognizer.supportsOnDeviceRecognition
        r.contextualStrings = hints
        turn += 1; turnStart = Date()
        let mine = turn
        feed.set(r)
        task = recognizer.recognitionTask(with: r) { [weak self] result, error in
            let text = result?.bestTranscription.formattedString ?? "", final = result?.isFinal ?? false, failed = error != nil
            Task { @MainActor in self?.heard(mine, text, final, failed) }
        }
    }

    private func heard(_ id: Int, _ text: String, _ final: Bool, _ failed: Bool) {
        guard id == turn, running else { return }
        if !text.isEmpty { failures = 0; onText(text, final) }
        guard failed || (final && text.isEmpty) else { return }
        // سكوت طويل بينهي الطلب عادي. فشل سريع متكرر يعني في مشكلة
        failures = Date().timeIntervalSince(turnStart) < 1 ? failures + 1 : 0
        if failures >= 5 { stop(); return onTrouble("التعرّف على الصوت وقف. المس الدائرة وجرّب مرة تانية.") }
        Task { try? await Task.sleep(for: .milliseconds(300)); if id == self.turn { self.listen() } }
    }

    /// وقف السماع بدون تسكير المايك (وقت ما ORDO بيحكي)
    func pause() { turn += 1; feed.set(nil); task?.cancel(); task = nil }

    func stop() {
        pause(); running = false
        engine.inputNode.removeTap(onBus: 0); engine.stop()
        try? AVAudioSession.sharedInstance().setActive(false, options: .notifyOthersOnDeactivation)
    }

    func restart() { guard running else { return }; engine.stop(); running = false; do { try start() } catch { onTrouble("المايك مشغول بتطبيق تاني.") } }
}
