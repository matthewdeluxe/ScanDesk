import Foundation

enum ColorMode: String, CaseIterable, Identifiable, Codable {
    case color, gray, blackAndWhite
    var id: Self { self }
    var title: String {
        switch self {
        case .color: "Color"
        case .gray: "Grayscale"
        case .blackAndWhite: "Black & White"
        }
    }
    var detail: String {
        switch self {
        case .color: "Photos, forms"
        case .gray: "Shades of gray"
        case .blackAndWhite: "Text, smallest file"
        }
    }
}

enum PaperSize: String, CaseIterable, Identifiable, Codable {
    case letter, legal
    var id: Self { self }
    var title: String { self == .letter ? "Letter" : "Legal" }
    var detail: String { self == .letter ? "8.5 × 11 in" : "8.5 × 14 in" }
    /// Size in inches.
    var inches: CGSize { self == .letter ? CGSize(width: 8.5, height: 11) : CGSize(width: 8.5, height: 14) }
}

enum ScanSource: String, CaseIterable, Identifiable, Codable {
    case feeder, flatbed
    var id: Self { self }
    var title: String { self == .feeder ? "Feeder" : "Flatbed" }
}

/// How aggressive "Skip blanks" is (the Windows version's BlankPageLevels).
enum BlankLevel: String, CaseIterable, Identifiable, Codable {
    case gentle, normal, strict
    var id: Self { self }
    var title: String {
        switch self {
        case .gentle: "Gentle"
        case .normal: "Normal"
        case .strict: "Strict"
        }
    }
    var detail: String {
        switch self {
        case .gentle: "Keep light pages"
        case .normal: "Typical blank pages"
        case .strict: "Drop more pages"
        }
    }
    /// Largest share of dark pixels a page can have and still count as blank. Normal is the value
    /// the Mac app has always used; Gentle and Strict scale it the way Windows scales its coverage
    /// setting (8, 15 and 25).
    nonisolated var maxDarkShare: Double {
        switch self {
        case .gentle: 0.0005 * 8 / 15
        case .normal: 0.0005
        case .strict: 0.0005 * 25 / 15
        }
    }
}

/// The scan settings a preset sets in one click (the Windows version's ScanProfile).
struct ScanProfile: Codable, Equatable {
    var source: ScanSource = .feeder
    var twoSided = false
    var colorMode: ColorMode = .color
    var dpi = 300
    var paper: PaperSize = .letter
    var skipBlank = true
    var blankSensitivity: BlankLevel = .normal
    var deskew = true
    var ocr = true

    /// Full description, e.g. "Two-sided  ·  Black & White  ·  300 dpi  ·  Letter  ·  OCR".
    var summary: String {
        var parts = [source == .flatbed ? "Flatbed" : twoSided ? "Two-sided" : "One-sided",
                     colorMode.title, "\(dpi) dpi", paper.title]
        if skipBlank && blankSensitivity != .normal { parts.append("\(blankSensitivity.title) blanks") }
        if ocr { parts.append("OCR") }
        return parts.joined(separator: "  ·  ")
    }

    /// Short description for a preset, e.g. "2-sided · B&W · OCR".
    var short: String {
        let color = switch colorMode {
        case .gray: "Gray"
        case .blackAndWhite: "B&W"
        case .color: "Color"
        }
        var parts = [source == .flatbed ? "Flatbed" : twoSided ? "2-sided" : "1-sided", color]
        if dpi != 300 { parts.append("\(dpi) dpi") }
        if paper != .letter { parts.append(paper.title) }
        if skipBlank && blankSensitivity != .normal { parts.append(blankSensitivity.title) }
        if ocr { parts.append("OCR") }
        return parts.joined(separator: " · ")
    }
}

/// The built-in presets, the same as the Windows version's.
enum Preset: String, CaseIterable, Identifiable {
    case letters, colorDocs, receipts, legal, photos, mine
    var id: Self { self }
    var title: String {
        switch self {
        case .letters: "Letters & Mail"
        case .colorDocs: "Color Documents"
        case .receipts: "Receipts"
        case .legal: "Legal Papers"
        case .photos: "Photos"
        case .mine: "My Preset"
        }
    }
    /// The settings this preset sets. My Preset is whatever the user saved, or nil if nothing yet.
    func profile(myPreset: ScanProfile?) -> ScanProfile? {
        switch self {
        case .letters: ScanProfile(twoSided: true, colorMode: .blackAndWhite)
        case .colorDocs: ScanProfile(twoSided: true, colorMode: .color)
        case .receipts: ScanProfile(twoSided: false, colorMode: .gray)
        case .legal: ScanProfile(twoSided: true, colorMode: .blackAndWhite, paper: .legal)
        case .photos: ScanProfile(twoSided: false, colorMode: .color, dpi: 600, skipBlank: false, deskew: false, ocr: false)
        case .mine: myPreset
        }
    }
}

/// The options the user picks in the sidebar. Saved to UserDefaults
/// (the Windows version keeps the same values in %AppData%\ScanDesk\settings.json).
struct AppSettings: Codable, Equatable {
    var deviceKey: String?
    var myPreset: ScanProfile?
    var source: ScanSource = .feeder
    var twoSided = false
    var colorMode: ColorMode = .color
    var dpi = 300
    var paper: PaperSize = .letter
    var skipBlank = true
    var blankSensitivity: BlankLevel = .normal
    var deskew = true
    var ocr = true
    var autoSave = false
    var openAfterSave = false
    var saveFolder: String = FileManager.default
        .urls(for: .documentDirectory, in: .userDomainMask)[0]
        .appendingPathComponent("Scans").path

    private static let key = "ScanDeskSettings"

    init() {}

    /// Reads saved settings field by field, so settings saved by an older version (without
    /// presets or blank levels) keep everything they have and use defaults for the rest.
    init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: CodingKeys.self)
        let d = AppSettings()
        deviceKey = try c.decodeIfPresent(String.self, forKey: .deviceKey)
        myPreset = try? c.decodeIfPresent(ScanProfile.self, forKey: .myPreset)
        source = (try? c.decodeIfPresent(ScanSource.self, forKey: .source)) ?? d.source
        twoSided = (try? c.decodeIfPresent(Bool.self, forKey: .twoSided)) ?? d.twoSided
        colorMode = (try? c.decodeIfPresent(ColorMode.self, forKey: .colorMode)) ?? d.colorMode
        dpi = (try? c.decodeIfPresent(Int.self, forKey: .dpi)) ?? d.dpi
        paper = (try? c.decodeIfPresent(PaperSize.self, forKey: .paper)) ?? d.paper
        skipBlank = (try? c.decodeIfPresent(Bool.self, forKey: .skipBlank)) ?? d.skipBlank
        blankSensitivity = (try? c.decodeIfPresent(BlankLevel.self, forKey: .blankSensitivity)) ?? d.blankSensitivity
        deskew = (try? c.decodeIfPresent(Bool.self, forKey: .deskew)) ?? d.deskew
        ocr = (try? c.decodeIfPresent(Bool.self, forKey: .ocr)) ?? d.ocr
        autoSave = (try? c.decodeIfPresent(Bool.self, forKey: .autoSave)) ?? d.autoSave
        openAfterSave = (try? c.decodeIfPresent(Bool.self, forKey: .openAfterSave)) ?? d.openAfterSave
        saveFolder = (try? c.decodeIfPresent(String.self, forKey: .saveFolder)) ?? d.saveFolder
    }

    /// The scan options as a preset, to compare with the presets and to save as My Preset.
    var currentProfile: ScanProfile {
        get {
            ScanProfile(source: source, twoSided: twoSided, colorMode: colorMode, dpi: dpi, paper: paper,
                        skipBlank: skipBlank, blankSensitivity: blankSensitivity, deskew: deskew, ocr: ocr)
        }
        set {
            source = newValue.source
            twoSided = newValue.twoSided
            colorMode = newValue.colorMode
            dpi = newValue.dpi
            paper = newValue.paper
            skipBlank = newValue.skipBlank
            blankSensitivity = newValue.blankSensitivity
            deskew = newValue.deskew
            ocr = newValue.ocr
        }
    }

    static func load() -> AppSettings {
        guard let data = UserDefaults.standard.data(forKey: key),
              let s = try? JSONDecoder().decode(AppSettings.self, from: data) else { return AppSettings() }
        return s
    }

    func save() {
        if let data = try? JSONEncoder().encode(self) {
            UserDefaults.standard.set(data, forKey: Self.key)
        }
    }
}
