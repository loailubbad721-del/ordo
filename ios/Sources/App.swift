import SwiftUI

extension Color {
    static let ground = Color(white: 0.045), deep = Color(white: 0.14)
    static let ink = Color(white: 0.045), silver = Color(white: 0.77), soft = Color(white: 0.67)
}

@main struct OrdoApp: App {
    @StateObject private var ordo = Ordo.shared
    @Environment(\.scenePhase) private var phase
    var body: some Scene {
        WindowGroup {
            Home().environmentObject(ordo).environment(\.layoutDirection, .rightToLeft).fontDesign(.rounded).preferredColorScheme(.dark).tint(.silver)
                .onOpenURL { u in
                    guard let q = URLComponents(url: u, resolvingAgainstBaseURL: false)?.queryItems?.first(where: { $0.name == "q" })?.value else { return }
                    Task { await ordo.run(q) }
                }
                .task { // للفحص الآلي بس: ORDO_DEMO="أمر|أمر"
                    guard let demo = ProcessInfo.processInfo.environment["ORDO_DEMO"] else { return }
                    ordo.voice = false
                    for c in demo.split(separator: "|") { await ordo.run(String(c)) }
                }
        }
        .onChange(of: phase, initial: true) { _, p in if ProcessInfo.processInfo.environment["ORDO_DEMO"] == nil { ordo.scene(p) } }
    }
}

struct Home: View {
    @EnvironmentObject var ordo: Ordo
    @State private var text = ""
    @State private var sheet: Sheet?
    enum Sheet: String, Identifiable { case notes, setup; var id: String { rawValue } }

    var body: some View {
        VStack(spacing: 16) {
            HStack {
                Button("ملاحظات") { sheet = .notes }.buttonStyle(Pill())
                Spacer()
                if let t = ordo.timer, t > Date() { Text(timerInterval: Date()...t).monospacedDigit().fontWeight(.bold).foregroundStyle(Color.silver).frame(width: 70) }
                Spacer()
                Button { sheet = .setup } label: { Image("Me").resizable().scaledToFill().frame(width: 44, height: 44).clipShape(.circle) }.accessibilityLabel("الإعداد")
            }
            Spacer(minLength: 8)
            Mouth(face: ordo.face) { ordo.toggle() }
            Spacer(minLength: 8)
            VStack(spacing: 10) {
                if !ordo.heard.isEmpty { Bubble(text: ordo.heard, fill: .white, side: .leading) }
                Bubble(text: ordo.reply, fill: .silver, side: .trailing)
                if ordo.asking == "confirm" {
                    HStack { Spacer(); Button("نعم") { ordo.answer("نعم") }.buttonStyle(Pill(fill: .white, ink: .ink)); Button("لا") { ordo.answer("لا") }.buttonStyle(Pill()) }
                }
                if let u = ordo.link { HStack { Spacer(); Link("لو ما فتح، من هون", destination: u).buttonStyle(Pill(fill: .white, ink: .ink)) } }
            }
            HStack {
                TextField("", text: $text, prompt: Text("أو كتابة: افتح واتساب").foregroundStyle(Color.soft)).submitLabel(.go).onSubmit(send)
                    .padding(.horizontal, 18).frame(height: 50).background(Color.deep, in: .capsule)
                Button("نفّذ", action: send).buttonStyle(Pill(fill: .white, ink: .ink, height: 50))
            }
        }
        .padding(.horizontal, 20).padding(.vertical, 12).foregroundStyle(.white).background(Color.ground.ignoresSafeArea())
        .sheet(item: $sheet) { s in Group { if s == .notes { Notes() } else { Setup() } }.environmentObject(ordo).environment(\.layoutDirection, .rightToLeft).fontDesign(.rounded) }
    }
    private func send() { let t = text; text = ""; ordo.answer(t) }
}

struct Mouth: View {
    let face: Ordo.Face
    let tap: () -> Void
    @State private var wave = false
    @Environment(\.accessibilityReduceMotion) private var still
    private var label: String { switch face { case .rest: "المس واحكي"; case .listening: "سامعك"; case .speaking: ""; case .done: "تمّ" } }
    private var full: Bool { face == .speaking || face == .done }
    var body: some View {
        Button(action: tap) {
            ZStack {
                if face == .listening && !still {
                    Circle().stroke(Color.silver, lineWidth: 4).scaleEffect(wave ? 1.22 : 1).opacity(wave ? 0 : 1)
                        .animation(.easeOut(duration: 1.5).repeatForever(autoreverses: false), value: wave).onAppear { wave = true }.onDisappear { wave = false }
                }
                Circle().fill(full ? Color.silver : .clear)
                Circle().strokeBorder(face == .rest ? Color.white : .silver, lineWidth: face == .listening ? 18 : 42)
                Text(label).font(.title3.weight(.semibold)).foregroundStyle(full ? Color.ink : .white)
            }
            .frame(maxWidth: 270, maxHeight: 270).aspectRatio(1, contentMode: .fit).contentShape(.circle)
        }
        .buttonStyle(.plain).animation(.spring(duration: 0.35, bounce: 0.35), value: face).accessibilityLabel(face == .listening ? "إيقاف الاستماع" : "بدء الاستماع")
    }
}

struct Bubble: View {
    let text: String, fill: Color, side: HorizontalAlignment
    var body: some View {
        HStack {
            if side == .trailing { Spacer(minLength: 40) }
            Text(text).font(.title3.weight(.medium)).foregroundStyle(Color.ink).padding(.horizontal, 18).padding(.vertical, 11).background(fill, in: .rect(cornerRadius: 24))
            if side == .leading { Spacer(minLength: 40) }
        }
    }
}

struct Pill: ButtonStyle {
    var fill = Color.deep, ink = Color.white, height: CGFloat = 44
    func makeBody(configuration c: Configuration) -> some View {
        c.label.font(.callout.weight(.semibold)).padding(.horizontal, 18).frame(height: height).foregroundStyle(ink).background(fill, in: .capsule).opacity(c.isPressed ? 0.7 : 1)
    }
}

struct Notes: View {
    @EnvironmentObject var ordo: Ordo
    var body: some View {
        NavigationStack {
            List {
                ForEach(Array(ordo.notes.enumerated()), id: \.element) { _, n in
                    VStack(alignment: .leading) { Text(n.t); Text(Date(timeIntervalSince1970: n.at / 1000), format: .dateTime.day().month().hour().minute()).font(.footnote).foregroundStyle(.secondary) }
                }.onDelete { $0.sorted(by: >).forEach(ordo.removeNote) }
            }
            .overlay { if ordo.notes.isEmpty { ContentUnavailableView("ما في ملاحظات", systemImage: "circle", description: Text("بالصوت: سجل ملاحظة أشتري حليب")) } }
            .navigationTitle("الملاحظات")
        }.environment(\.locale, Locale(identifier: "ar"))
    }
}

struct Setup: View {
    @EnvironmentObject var ordo: Ordo
    @State private var cc = ""
    var body: some View {
        NavigationStack {
            Form {
                Section {
                    HStack(spacing: 14) {
                        Image("Me").resizable().scaledToFill().frame(width: 72, height: 72).clipShape(.circle)
                        Text(verbatim: "Loai Nidal Nabil Lubbad").font(.headline)
                    }
                    ScrollView(.horizontal, showsIndicators: false) {
                        HStack { ForEach(["P1", "P2", "P3"], id: \.self) { Image($0).resizable().scaledToFill().frame(width: 128, height: 160).clipShape(.rect(cornerRadius: 18)) } }
                    }
                }
                Section { Toggle("يبدأ يسمع أول ما يفتح", isOn: $ordo.auto); Toggle("يرد بصوته", isOn: $ordo.voice) }
                Section { Toggle("يضل يسمع برّا التطبيق", isOn: $ordo.outside) } footer: { Text("النقطة البرتقالية فوق يعني المايك شغّال. كلمة \"وقف\" بتسكّره، وبيتسكّر لحاله بعد 5 دقايق سكوت.") }
                Section { TextField("مثلاً 970", text: $cc).keyboardType(.numberPad).onChange(of: cc) { _, v in ordo.brain.country(v) } } header: { Text("مفتاح الدولة لواتساب") }
                Section { Text("جملة \"يا Siri، أوردو\" بتشتغل من فوق أي تطبيق، حتى لو ORDO مسكّر.") } header: { Text("Siri") }
            }.navigationTitle("الإعداد")
        }.onAppear { cc = ordo.brain.memory.cc }
    }
}
