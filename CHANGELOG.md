# Changelog

كل التغييرات المهمة في المشروع موثقة هنا، بصيغة [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Changed
- تفكيك `MainViewModel` إلى 4 ملفات partial وسحب المنطق النقي إلى `Core` (`SessionRestore`, `SessionPolicy`, `SettingsPolicy`, `MarkdownUrl`, `UntitledNumber`).
- تغطية الاختبارات ارتفعت إلى **88.6% سطر / 75.6% فرع** (87 اختبار) بعد أن كانت 55 اختباراً.

### Added
- `LICENSE` (MIT)، `CHANGELOG.md`، `.editorconfig`، `Directory.Build.props` (analyzers)، `.github/dependabot.yml`.
- خطوة `dotnet format --verify-no-changes` في الـ CI.

## [1.1.0] - 2026-12-23

### Changed
- ترقية المشروع من .NET 5 (منتهي الدعم) إلى **.NET 8 LTS** (`net8.0-windows` للواجهة، `net8.0` للـ Core والاختبارات).
- إضافة `global.json` لتثبيت إصدار SDK 8.
- وصف الـ Release على GitHub أصبح تلقائياً ويتضمن متطلبات التشغيل.

### Removed
- كل إعدادات تجاوز نهاية الدعم (`RollForward`, `CheckEolTargetFramework`, `SuppressTfmSupportBuildWarnings`).

## [1.0.0] - 2026-12-23

### Added
- أول إصدار عام: محرر وعارض Markdown لـ Windows مع دعم RTL/LTR، معاينة حية، تبويبات متعددة، بحث واستبدال، تصدير HTML/PDF، ثيم فاتح وداكن.
- CI على GitHub Actions (build + test) و Release workflow تلقائي عند الـ Tag.
- 55 اختبار وحدة لمكتبة `MarkdownStudio.Core`.
