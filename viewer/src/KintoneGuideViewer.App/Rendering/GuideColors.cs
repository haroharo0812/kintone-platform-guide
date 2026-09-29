using System.Drawing;
using KintoneGuideViewer.Core;

namespace KintoneGuideViewer.App.Rendering;

/// <summary>画面全体で使う配色。HTML 成果物の配色に合わせている。</summary>
internal static class GuideColors
{
    /// <summary>アクセント（青）。</summary>
    public static readonly Color Accent = Color.FromArgb(0x0B, 0x5A, 0xA6);

    /// <summary>アクセント 2（緑）。</summary>
    public static readonly Color Accent2 = Color.FromArgb(0x0B, 0x7A, 0x5C);

    /// <summary>見出し色。</summary>
    public static readonly Color Heading = Color.FromArgb(0x0D, 0x2B, 0x4E);

    /// <summary>本文色。</summary>
    public static readonly Color Ink = Color.FromArgb(0x1F, 0x24, 0x30);

    /// <summary>補助的な文字色。</summary>
    public static readonly Color SubText = Color.FromArgb(0x5A, 0x62, 0x70);

    /// <summary>罫線色。</summary>
    public static readonly Color Line = Color.FromArgb(0xDD, 0xE1, 0xE8);

    /// <summary>表の見出し背景。</summary>
    public static readonly Color TableHeader = Color.FromArgb(0xEE, 0xF1, 0xF6);

    /// <summary>表の交互行。</summary>
    public static readonly Color TableZebra = Color.FromArgb(0xFA, 0xFB, 0xFD);

    /// <summary>節見出しの背景。</summary>
    public static readonly Color HeadingBack = Color.FromArgb(0xEE, 0xF3, 0xF9);

    /// <summary>リンク色。</summary>
    public static readonly Color Link = Color.FromArgb(0x0B, 0x5A, 0xA6);

    /// <summary>コードの背景。</summary>
    public static readonly Color CodeBack = Color.FromArgb(0x10, 0x18, 0x26);

    /// <summary>コードの文字色。</summary>
    public static readonly Color CodeFore = Color.FromArgb(0xDC, 0xE6, 0xF2);

    /// <summary>警告色。</summary>
    public static readonly Color Danger = Color.FromArgb(0xB3, 0x26, 0x1E);

    /// <summary>注意喚起ボックスの枠色と背景色。</summary>
    public static (Color Bar, Color Back, string Label) ForCallout(CalloutKind kind) => kind switch
    {
        CalloutKind.Lead => (Accent, Color.FromArgb(0xF6, 0xF8, 0xFB), "要旨"),
        CalloutKind.Danger => (Color.FromArgb(0xE6, 0xB1, 0xAC), Color.FromArgb(0xFD, 0xF0, 0xEF), "注意"),
        CalloutKind.Note => (Color.FromArgb(0xB8, 0xCD, 0xEA), Color.FromArgb(0xEE, 0xF3, 0xFB), "補足"),
        CalloutKind.Green => (Color.FromArgb(0xA9, 0xD8, 0xBD), Color.FromArgb(0xEE, 0xF8, 0xF2), "補足"),
        CalloutKind.One => (Accent2, Color.FromArgb(0xEE, 0xF8, 0xF2), "ひとことで"),
        _ => (Color.FromArgb(0xF0, 0xD4, 0x88), Color.FromArgb(0xFF, 0xF8, 0xE6), "注意"),
    };

    /// <summary>バッジの色。</summary>
    public static Color ForBadge(BadgeKind kind) => kind switch
    {
        BadgeKind.Official => Color.FromArgb(0x0B, 0x7A, 0x5C),
        BadgeKind.Vendor => Color.FromArgb(0x0F, 0x5F, 0xA8),
        BadgeKind.Media => Color.FromArgb(0xB4, 0x53, 0x09),
        BadgeKind.Community => Color.FromArgb(0x7C, 0x3A, 0xED),
        BadgeKind.Unverified => Color.FromArgb(0x6B, 0x72, 0x80),
        BadgeKind.New => Color.FromArgb(0x8A, 0x1C, 0x7C),
        BadgeKind.Wide => Color.FromArgb(0x5B, 0x3F, 0xB5),
        BadgeKind.Standard => Color.FromArgb(0x0F, 0x5F, 0xA8),
        BadgeKind.Lite => Color.FromArgb(0x6B, 0x72, 0x80),
        _ => SubText,
    };

    /// <summary>文書の種別に対応する色。</summary>
    public static Color ForDocument(DocumentKind kind) => kind == DocumentKind.Main ? Accent : Accent2;
}
