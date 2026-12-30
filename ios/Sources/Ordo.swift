import AVFoundation
import Contacts
import SwiftUI
import UserNotifications

@MainActor final class Ordo: NSObject, ObservableObject {
    static let shared = Ordo()
    enum Face { case rest, listening, speaking, done }

    @Published var face = Face.rest
    @Published var heard = ""
    @Published var reply = "أنا ORDO. شو بدك أعمل؟"
    @Published var asking = ""
    @Published var link: URL?
    @Published var notes: [Note] = []
    @Published var timer: Date?
    @Published var active = false
    @AppStorage("auto") var auto = true
    @AppStorage("voice") var voice = true
    @AppStorage("outside") var outside = true

    let brain = Brain()
    private let ear = Ear(), mouth = AVSpeechSynthesizer()
    private var settle: Task<Void, Never>?, spoken: CheckedContinuation<Void, Never>?, lastHeard = Date()
    private var busy = false

    override init() {
        super.init()
        notes = brain.memory.notes
        mouth.delegate = self
        UNUserNotificationCenter.current().delegate = self
        ear.onText = { [weak self] in self?.hearing($0, $1) }
        ear.onTrouble = { [weak self] in self?.rest(); self?.reply = $0 }
        let center = NotificationCenter.default
        center.addObserver(forName: AVAudioSession.interruptionNotification, object: nil, queue: .main) { [weak self] n in
            let ended = (n.userInfo?[AVAudioSessionInterruptionTypeKey] as? UInt) == AVAudioSession.InterruptionType.ended.rawValue
            Task { @MainActor in if ended, let self, self.active { self.ear.restart() } }
        }
        center.addObserver(forName: .AVAudioEngineConfigurationChange, object: nil, queue: .main) { [weak self] _ in
            Task { @MainActor in if let self, self.active { self.ear.restart() } }
        }
        Task { while true { try? await Task.sleep(for: .seconds(20)); self.tidy() } }
    }

    // MARK: السماع

    func activate() async {
        guard !active else { return }
        guard await Ear.allowed() else { reply = "اسمح لـ ORDO بالمايك والتعرّف على الكلام من إعدادات الآيفون."; return }
        await loadContacts()
        _ = try? await UNUserNotificationCenter.current().requestAuthorization(options: [.alert, .sound])
        do { try ear.start(); active = true; face = .listening; heard = ""; lastHeard = Date() }
        catch { reply = "المايك مشغول بتطبيق تاني." }
    }
    func rest() { settle?.cancel(); hush(); ear.stop(); active = false; face = .rest }
    func toggle() {
        if face == .speaking { hush() } else if active { rest() } else { Task { await activate() } }
    }
    private func hearing(_ text: String, _ final: Bool) {
        guard !busy else { return }
        heard = text; lastHeard = Date(); settle?.cancel()
        let wait = final ? 0 : brain.patience(text)
        settle = Task { try? await Task.sleep(for: .seconds(wait)); if !Task.isCancelled { await run(text) } }
    }
    private func tidy() {
        guard active, !busy else { return }
        let away = UIApplication.shared.applicationState == .background
        // المايك ما بيضل مفتوح للأبد: 5 دقايق سكوت برّا التطبيق وبيرتاح لحاله
        if away, Date().timeIntervalSince(lastHeard) > 300 { rest() }
    }
    func scene(_ phase: ScenePhase) {
        if phase == .background, !outside { rest() }
        if phase == .active, auto, !active { Task { await activate() } }
    }

    // MARK: التنفيذ

    func run(_ text: String) async {
        let said = text.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !said.isEmpty, !busy else { return }
        busy = true; settle?.cancel(); ear.pause()
        heard = said; link = nil
        let t = brain.step(said)
        notes = brain.memory.notes; asking = t.ask ?? ""
        if let s = t.say { reply = s }
        if let e = t.effect { apply(e) }
        if let s = t.url, !s.isEmpty, let u = URL(string: s) { await open(u) }
        else if let s = t.say { await speak(s) }
        busy = false
        if t.stop == true { return rest() }
        if active { face = .listening; ear.listen() } else { face = .rest }
    }
    private func open(_ u: URL) async {
        link = u; face = .done
        if UIApplication.shared.applicationState == .active {
            if await UIApplication.shared.open(u) { link = nil } else { reply = "ما قدرت أفتحه. يمكن التطبيق مش موجود على جوالك."; await speak(reply) }
        } else {
            // iOS بيمنع أي تطبيق يفتح غيره وهو بالخلفية، فبيطلع إشعار بكبسة وحدة
            let c = UNMutableNotificationContent()
            c.title = reply; c.body = "المس هون للتنفيذ"; c.userInfo = ["url": u.absoluteString]; c.interruptionLevel = .active
            try? await UNUserNotificationCenter.current().add(UNNotificationRequest(identifier: "open", content: c, trigger: nil))
            await speak("جاهز، المس الإشعار.")
        }
    }
    private func apply(_ e: Turn.Effect) {
        switch e.type {
        case "torch":
            guard let d = AVCaptureDevice.default(for: .video), d.hasTorch, (try? d.lockForConfiguration()) != nil else { reply = "ما قدرت أوصل للكشاف."; return }
            d.torchMode = e.on == true ? .on : .off; d.unlockForConfiguration()
        case "light":
            guard let s = (UIApplication.shared.connectedScenes.first as? UIWindowScene)?.screen else { return }
            s.brightness = min(1, max(0, e.to ?? s.brightness + (e.by ?? 0)))
        case "remind": if let at = e.at { notify(e.text ?? "تنبيه", at: Date(timeIntervalSince1970: at / 1000), id: UUID().uuidString) }
        case "timer": if let s = e.sec { timer = Date().addingTimeInterval(s); notify("خلص المؤقت", at: timer!, id: "timer") }
        case "timerOff": timer = nil; UNUserNotificationCenter.current().removePendingNotificationRequests(withIdentifiers: ["timer"])
        default: break
        }
    }
    private func notify(_ text: String, at: Date, id: String) {
        let c = UNMutableNotificationContent(); c.title = text; c.body = "ORDO"; c.sound = .default
        let trigger = UNTimeIntervalNotificationTrigger(timeInterval: max(1, at.timeIntervalSinceNow), repeats: false)
        UNUserNotificationCenter.current().add(UNNotificationRequest(identifier: id, content: c, trigger: trigger))
    }
    func removeNote(_ i: Int) { brain.removeNote(i); notes = brain.memory.notes }
    func answer(_ text: String) { hush(); Task { await run(text) } }

    private func loadContacts() async {
        let store = CNContactStore()
        guard (try? await store.requestAccess(for: .contacts)) == true else { return }
        let list = await Task.detached { () -> [Person] in
            var out: [Person] = []
            let keys = [CNContactFormatter.descriptorForRequiredKeys(for: .fullName), CNContactPhoneNumbersKey as CNKeyDescriptor]
            try? store.enumerateContacts(with: CNContactFetchRequest(keysToFetch: keys)) { c, _ in
                let mobile = c.phoneNumbers.first { [CNLabelPhoneNumberMobile, CNLabelPhoneNumberiPhone].contains($0.label) } ?? c.phoneNumbers.first
                guard let name = CNContactFormatter.string(from: c, style: .fullName), let raw = mobile?.value.stringValue else { return }
                let plus = raw.trimmingCharacters(in: .whitespaces).hasPrefix("+") ? "+" : ""
                out.append(Person(name: name, num: plus + raw.compactMap { $0.wholeNumberValue }.map(String.init).joined()))
            }
            return out
        }.value
        brain.contacts(list)
        ear.hints = ["واتساب", "انستغرام", "يوتيوب", "تيك توك", "سناب شات", "أوردو"] + list.prefix(90).map(\.name)
    }

    // MARK: الحكي

    private func speak(_ text: String) async {
        guard voice, !text.isEmpty else { return }
        face = .speaking
        let u = AVSpeechUtterance(string: text)
        u.voice = AVSpeechSynthesisVoice(language: "ar-SA"); u.rate = 0.54
        await withCheckedContinuation { c in spoken = c; mouth.speak(u) }
    }
    private func hush() { mouth.stopSpeaking(at: .immediate); finished() }
    private func finished() { spoken?.resume(); spoken = nil }
}

extension Ordo: AVSpeechSynthesizerDelegate {
    nonisolated func speechSynthesizer(_ s: AVSpeechSynthesizer, didFinish u: AVSpeechUtterance) { Task { @MainActor in self.finished() } }
}

extension Ordo: UNUserNotificationCenterDelegate {
    nonisolated func userNotificationCenter(_ c: UNUserNotificationCenter, willPresent n: UNNotification) async -> UNNotificationPresentationOptions { [.banner, .sound] }
    nonisolated func userNotificationCenter(_ c: UNUserNotificationCenter, didReceive r: UNNotificationResponse) async {
        guard let s = r.notification.request.content.userInfo["url"] as? String, let u = URL(string: s) else { return }
        await MainActor.run { self.link = nil; UIApplication.shared.open(u) }
    }
}
