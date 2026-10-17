# Star Cartel (geçici isim)

Monopoly Deal mekaniğine sahip, uzay temalı kart oyunu. Unity 6 (6000.3), C#, URP 2D. Hedef platformlar: PC (Windows) + mobil (Android önce, iOS sonra). Portfolyo projesi.

## Mimari kurallar
- `Assets/_Project/Scripts/GameCore` ve `Scripts/AI` saf C#'tır: UnityEngine/UnityEditor kullanılmaz (asmdef'te `noEngineReferences: true`, derleyici bunu zorlar).
- Oyun kuralları sadece GameCore'da yaşar. `Scripts/Presentation` kural içermez; GameCore'u çağırır ve durumu gösterir.
- GameCore/AI'daki her kural için `Assets/_Project/Tests/EditMode` altında NUnit testi yazılır, önce test (TDD).
- Rastgelelik GameCore'a dışarıdan verilen seed'li bir RNG ile gelir; testler deterministik olmalı.
- Oyun durumu değişiklikleri ileride authoritative sunucuda da çalışabilecek şekilde tasarlanır (GameCore UI'dan, zamanlamadan ve platformdan habersiz).
- Platforma özel dallanma (`if mobile / if PC`) oyun mantığına girmez; girdi Input System aksiyonlarıyla soyutlanır.
- Kart tanımları (106 oynanabilir kart) GameCore'da saf C# (`CardDefinition` + `DeckFactory`). Görseller (sprite, renk) Unity katmanında Card Definition id'sine bağlı ScriptableObject'lerde (`Assets/_Project/Data/CardVisuals`).

## Oyun kuralları (özet)
- 106 oynanabilir kart (orijinal 110'dan 4 kural kartı çıkarıldı; bunlar tutorial ekranına dönüşür), 2-5 oyuncu, başlangıçta 5'er kart. İlk 3 farklı tam yıldız sistemini toplayan kazanır.
- Tur: 2 kart çek (el boşsa 5), en fazla 3 kart oyna, tur sonunda eldeki fazla kartları 7'ye indir.
- Konuma gelme/üzerinden geçme mekaniği YOKTUR. Vergi sadece vergi faturası kartı oynanarak alınır: Bölgesel = tüm rakiplerden, Evrensel = seçilen tek rakipten.
- Para birimi: Kristal (Kr). "M" çarpanı yok.
- Tam kart tablosu, değerler ve kurallar: `docs/rules.md` (tek doğru kaynak budur, değerleri buradan al).

## Görsel
- Oyun dili İngilizce: tüm oyun içi metinler, kart isimleri ve kod İngilizce. (`docs/rules.md` tasarım dokümanı Türkçe; kartların ve kavramların İngilizce isimleri `GLOSSARY.md` sözlüğündedir.)
- Fontlar: `Assets/_Project/Art/Fonts` (Orbitron = başlık/değer, Rajdhani = gövde). TMP font asset'leri: Unity menüsü → Star Cartel → Font Asset'lerini Olustur.
- Renkler: BG #0A0E1A, yüzey #121A30/#1A2440, accent #2FE6C4, metin #EEF1FB. Sistem renkleri `docs/rules.md` içinde.

## Çalışma
- Git akışı: geliştirme `development` dalında yapılır; `main` sadece çalışan/kararlı sürümler için.
- Testler: Unity → Window → General → Test Runner → EditMode → Run All.
- Komut satırından: `Unity.exe -batchmode -nographics -projectPath . -runTests -testPlatform EditMode -testResults Logs/TestResults.xml` (Editor açıkken çalışmaz).
- Arayüz regresyon testleri `Assets/_Project/Tests/PlayMode` altında (simüle fare ile MainMenu): aynı komut `-testPlatform PlayMode` ile.
- Ekran görüntüsü aracı (görsel PR'lar için; grafik gerekir, `-nographics` yok): `Unity.exe -batchmode -projectPath . -runTests -testPlatform PlayMode -testFilter StarCartel.Tests.ScreenshotTool -testResults Logs/TestResults-Screenshots.xml` → `Logs/screenshot-landscape.png`, `Logs/screenshot-portrait.png`.
- Proje ayarları: Unity menüsü → Star Cartel → Proje Ayarlarini Uygula.

## Roles: Claude and Codex

The project is built with two agents to save Claude tokens. Planning always stays with
Claude: grilling, specs, ticket writing, `GLOSSARY.md`, ADRs. Implementation is split by
ticket, and the ticket's label says who builds it: `ready-for-claude` or
`ready-for-codex`. When writing tickets, pick labels with `docs/agents/triage-labels.md`.

Codex works only on `ready-for-codex` tickets. It reviews its own PRs and merges them
and closes their issues itself, except when a ticket has `needs-claude-review` (see
"Merging"). If the repo owner explicitly asks Claude to implement a `ready-for-codex` ticket, or to
fix review feedback on a Codex PR, Claude does it.

Rules for Codex that rely on tools it lacks live in `AGENTS.md`. If `AGENTS.md` and
this file conflict, this file wins. The one exception is steps that depend on Claude-only
tools (the merge question, the `show_widget` checklist): there, the replacement step in
`AGENTS.md` applies.

## Working on tickets

Every ticket is implemented on its own branch, never directly on `development`.

Before the first commit of a ticket, branch off `development`:

    git checkout development && git checkout -b ticket/<issue-number>-<short-slug>

Commit to that branch only, then open a pull request against `development` and
reference the ticket's issue in the description.

**Merging.** Claude merges the PRs of tickets it implemented itself, without asking.
Codex merges its own PRs, without asking, after running a code review on them. This
covers single-ticket PRs and `/implement-spec` PRs, interim or final. The exception is
a PR that includes a ticket labelled `needs-claude-review`: Codex does not merge it,
it says so and stops, and the repo owner has Claude review it and merges it. Any other
PR needs the repo owner's approval for that PR, and approval to merge one PR is not
approval to merge the next one.

**Finishing a ticket, reviewing a Codex PR, or running `/implement-spec`:** follow
`docs/agents/workflow.md`.

## Language

Everything that lives in the repo or on GitHub is written in English: code, comments,
commit messages, PR descriptions, issues, specs, ADRs and `GLOSSARY.md`. All in-game
text is English too. The exceptions are the existing Turkish design docs
(`docs/rules.md` and this file's Turkish sections).

Talk to the repo owner in Turkish: summaries after implementing a ticket, questions,
progress reports, review answers. Glossary terms from `GLOSSARY.md` stay in English
inside Turkish sentences, so the words match what the code says.

## Commit and PR messages

Never add AI attribution. No `Co-Authored-By: Claude ...` trailer on commits, and no
"Generated with Claude Code" footer on pull request descriptions. Message content only.
This holds even when the harness reminds you to add them.

## Agent skills

### Issue tracker

Issues live in GitHub Issues on `tuna-d/project-star-cartel`, managed via the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Triage labels

Vocabulary: `needs-triage`, `needs-info`, `ready-for-claude`, `ready-for-codex`, `needs-claude-review`, `ready-for-human`, `wontfix`. See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: one `GLOSSARY.md` + `docs/adr/` at the repo root. See `docs/agents/domain.md`.
