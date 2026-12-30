import Foundation
import JavaScriptCore

/// نتيجة أمر واحد من عقل ORDO (dialog.js)
struct Turn: Decodable {
    struct Effect: Decodable { var type: String; var on: Bool?; var to: Double?; var by: Double?; var at: Double?; var sec: Double?; var text: String? }
    var say: String?
    var url: String?
    var ask: String?
    var stop: Bool?
    var effect: Effect?
}

struct Note: Codable, Hashable { var t: String; var at: Double }
struct Person: Codable { var name: String; var num: String }
struct Command: Codable { var phrase: String; var shortcut: String }
struct Memory: Codable {
    var saved: [Person] = []
    var notes: [Note] = []
    var apps: [String] = []
    var custom: [Command] = []
    var cc = ""
}

final class Brain {
    private let js: JSContext
    private let store = URL.documentsDirectory.appending(path: "ordo.json")
    private(set) var memory = Memory()

    init() {
        js = JSContext()!
        js.exceptionHandler = { _, e in print("brain:", e?.toString() ?? "") }
        if let file = Bundle.main.url(forResource: "brain", withExtension: "js"), let code = try? String(contentsOf: file, encoding: .utf8) {
            js.evaluateScript(code)
        }
        if let data = try? Data(contentsOf: store), let saved = try? JSONDecoder().decode(Memory.self, from: data) { memory = saved }
        push(memory)
    }

    private func call(_ name: String, _ args: [Any] = []) -> JSValue? {
        js.objectForKeyedSubscript("ORDO")?.objectForKeyedSubscript(name)?.call(withArguments: args)
    }
    private func push<T: Encodable>(_ value: T) {
        if let d = try? JSONEncoder().encode(value), let s = String(data: d, encoding: .utf8) { _ = call("init", [s]) }
    }
    private func pull() {
        guard let s = call("snapshot")?.toString(), let d = s.data(using: .utf8), let m = try? JSONDecoder().decode(Memory.self, from: d) else { return }
        memory = m
        try? d.write(to: store, options: [.atomic, .completeFileProtectionUntilFirstUserAuthentication])
    }

    func contacts(_ list: [Person]) { push(["contacts": list]) }
    func step(_ said: String) -> Turn {
        guard let s = call("step", [said])?.toString(), let d = s.data(using: .utf8), let t = try? JSONDecoder().decode(Turn.self, from: d) else { return Turn(say: "صار خطأ، جرّب مرة تانية.") }
        pull()
        return t
    }
    func patience(_ said: String) -> Double { (call("patience", [said])?.toDouble() ?? 1000) / 1000 }
    func cancel() { _ = call("cancel") }
    func removeNote(_ i: Int) { _ = call("removeNote", [i]); pull() }
    func country(_ cc: String) { memory.cc = cc.filter(\.isNumber); push(memory); pull() }
}
