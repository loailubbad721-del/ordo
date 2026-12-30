import AppIntents

/// "يا Siri، أوردو" من فوق أي تطبيق
struct AskOrdo: AppIntent {
    static let title: LocalizedStringResource = "أمر لـ ORDO"
    static let description = IntentDescription("بيسأل عن الأمر وبينفّذه.")
    static let openAppWhenRun = true
    @Parameter(title: "الأمر", requestValueDialog: "شو بدك؟") var command: String
    @MainActor func perform() async throws -> some IntentResult { await Ordo.shared.run(command); return .result() }
}

struct TalkToOrdo: AppIntent {
    static let title: LocalizedStringResource = "فتح ORDO والاستماع"
    static let openAppWhenRun = true
    @MainActor func perform() async throws -> some IntentResult { await Ordo.shared.activate(); return .result() }
}

struct OrdoShortcuts: AppShortcutsProvider {
    static var appShortcuts: [AppShortcut] {
        AppShortcut(intent: AskOrdo(), phrases: ["\(.applicationName)", "أمر \(.applicationName)", "احكي مع \(.applicationName)"], shortTitle: "أمر", systemImageName: "circle.fill")
        AppShortcut(intent: TalkToOrdo(), phrases: ["افتح \(.applicationName)", "شغل \(.applicationName)"], shortTitle: "استماع", systemImageName: "mic.fill")
    }
}
