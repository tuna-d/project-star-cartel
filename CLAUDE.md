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
- Komut satırından her Unity çalıştırması `tools/unity.ps1` ile (eksik ortam değişkenlerini tamamlar, sonuç özetini yazar; Editor bu checkout'u açıkken çalışmaz): `powershell -NoProfile -ExecutionPolicy Bypass -File tools/unity.ps1 -Tests EditMode` (veya `-Tests PlayMode`, `-Filter "StarCartel.Tests.X|StarCartel.Tests.Y"`).
- Yeni worktree'ye Library: `tools/provision-library.ps1` (bitmiş bir worktree'den `-From` ile taşır, yoksa tek kopya alır). Diff'in kaldırdığı adlara bakan diğer test sınıfları: `tools/affected-tests.ps1 -Base <dal>`.
- Arayüz regresyon testleri `Assets/_Project/Tests/PlayMode` altında (simüle fare ile MainMenu).
- Ekran görüntüsü aracı (görsel PR'lar için): `tools/unity.ps1 -Tests PlayMode -Filter StarCartel.Tests.ScreenshotTool` → `Logs/screenshot-landscape.png`, `Logs/screenshot-portrait.png`.
- Proje ayarları: Unity menüsü → Star Cartel → Proje Ayarlarini Uygula.

## Roles: Claude and Codex

Planning always stays with Claude: grilling, specs, ticket writing, `GLOSSARY.md`, ADRs.
Implementation is split by ticket label (`docs/agents/triage-labels.md`): `ready-for-claude`
is built by Claude subagents, `ready-for-codex` by GPT subagents, and `needs-art`
(image or music creation) by the repo owner.

The work runs in T3 Code. Claude runs `/implement-spec` as the orchestrator and delegates
Codex tickets to GPT subagents; there is no separate Codex session. Rules for the run,
including model choice and review: `docs/agents/workflow.md`. Rules for a Codex subagent:
`AGENTS.md`. If `AGENTS.md` and this file conflict, this file wins.

## Working on tickets

Outside `/implement-spec`, every ticket is implemented on its own branch, never directly
on `development`. Before the first commit, branch off `development`:

    git checkout development && git checkout -b ticket/<issue-number>-<short-slug>

Commit to that branch only, then open a pull request against `development` and
reference the ticket's issue in the description.

**Merging.** Claude merges the PRs of tickets it implemented itself, without asking, and
the single PR of an `/implement-spec` run too. A Codex PR opened outside
`/implement-spec` needs the repo owner's approval for that PR; approval to merge one PR
is not approval to merge the next one.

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
