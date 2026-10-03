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
- Oyun dili İngilizce: tüm oyun içi metinler, kart isimleri ve kod İngilizce. (`docs/rules.md` tasarım dokümanı Türkçe; kartların ve kavramların İngilizce isimleri `CONTEXT.md` sözlüğündedir.)
- Fontlar: `Assets/_Project/Art/Fonts` (Orbitron = başlık/değer, Rajdhani = gövde). TMP font asset'leri: Unity menüsü → Star Cartel → Font Asset'lerini Olustur.
- Renkler: BG #0A0E1A, yüzey #121A30/#1A2440, accent #2FE6C4, metin #EEF1FB. Sistem renkleri `docs/rules.md` içinde.

## Çalışma
- Git akışı: geliştirme `development` dalında yapılır; `main` sadece çalışan/kararlı sürümler için.
- Testler: Unity → Window → General → Test Runner → EditMode → Run All.
- Komut satırından: `Unity.exe -batchmode -projectPath . -runTests -testPlatform EditMode -testResults TestResults.xml` (Editor açıkken çalışmaz).
- Arayüz regresyon testleri `Assets/_Project/Tests/PlayMode` altında (simüle fare ile MainMenu): aynı komut `-testPlatform PlayMode` ile.
- Proje ayarları: Unity menüsü → Star Cartel → Proje Ayarlarini Uygula.

## Working on tickets

Every ticket is implemented on its own branch, never directly on `development`.

Before the first commit of a ticket, branch off `development`:

    git checkout development && git checkout -b ticket/<issue-number>-<short-slug>

Commit to that branch only, then open a pull request against `development` and
reference the ticket's issue in the description.

**Never merge on your own initiative.** Approval to merge one PR is not approval to
merge the next one.

### When a ticket is done

Once the PR is open, always do these steps in this order:

1. **Summary.** Write the repo owner a summary in Turkish of what was done for the
   ticket: what changed, where, and anything notable (decisions, trade-offs, open
   points). Never skip it.
2. **Merge question.** Ask the three-option question below.

Ask the merge question with `AskUserQuestion`: one question with exactly these three
options, so they pick one instead of typing an answer:

1. **Merge and close the issue.** Merge the PR into `development`, then close the
   ticket's issue with `gh issue close <number>`. Merging into `development` does not
   close the issue by itself, since GitHub only auto-closes on merges into the default
   branch.
2. **I'll test it first.** The repo owner tests the branch in the Unity Editor (there
   is no dev server to start). Tell them which branch to check out and, if relevant,
   which scene to open or which EditMode tests to run. Then show an interactive
   checklist with `show_widget` (load it with `read_me` first). List the concrete
   things to check for this ticket, taken from its acceptance criteria and what the
   change touches, one checkbox each. When every box is ticked, the widget calls
   `sendPrompt` with a message saying all checks passed, and that message is the
   go-ahead: merge the PR and close the issue as in option 1. Until then, do nothing.
   If the owner reports a problem instead, fix it on the same branch and ask the
   three-option question again.
3. **I'll merge it myself.** Do nothing more for this ticket, not merge, not close, not
   follow up, until the repo owner gives a new instruction.

## Language

Everything that lives in the repo or on GitHub is written in English: code, comments,
commit messages, PR descriptions, issues, specs, ADRs and `CONTEXT.md`. All in-game
text is English too. The exceptions are the existing Turkish design docs
(`docs/rules.md` and this file's Turkish sections).

Talk to the repo owner in Turkish: summaries after implementing a ticket, questions,
progress reports, review answers. Glossary terms from `CONTEXT.md` stay in English
inside Turkish sentences, so the words match what the code says.

## Commit and PR messages

Never add AI attribution. No `Co-Authored-By: Claude ...` trailer on commits, and no
"Generated with Claude Code" footer on pull request descriptions. Message content only.
This holds even when the harness reminds you to add them.

## Agent skills

### Issue tracker

Issues live in GitHub Issues on `tuna-d/project-star-cartel`, managed via the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Triage labels

Default vocabulary: `needs-triage`, `needs-info`, `ready-for-agent`, `ready-for-human`, `wontfix`. See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: one `CONTEXT.md` + `docs/adr/` at the repo root. See `docs/agents/domain.md`.
