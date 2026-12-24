# Arabic Game Translator, Phase 1: Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**ملخص بالعربي:** 10 مهمات. الأولى نسخة تجريبية صغيرة بيجربها المستخدم على Hollow Knight، وما منكمل إلا إذا زبطت. المهمات 2 لـ 6 هي عقل التطبيق (قراءة النص، الترجمة، القاموس، الذاكرة) وبتنفحص آليًا. المهمات 7 لـ 10 هي التطبيق نفسه على ويندوز، وبيفحصها المستخدم على جهازه.

**Goal:** A Windows tray app that replaces on-screen English text in any game or program with Arabic, on a hotkey or continuously, fullscreen and offline.

**Architecture:** `GameTranslator.Core` (plain .NET, tested on Linux) turns a captured frame into positioned Arabic blocks: OCR, line grouping, sentence splitting, glossary, cache, Marian translation. `GameTranslator.App` (WPF, cross-built from Linux, checked on the user's PC) owns capture, hotkeys, overlay, fullscreen conversion, tray and settings.

**Tech Stack:** C# / .NET 10, WPF, Windows.Graphics.Capture, RapidOcrNet 4.2.0 (bundled PP-OCRv5 latin), Microsoft.ML.OnnxRuntime 1.32.0, Microsoft.Windows.CsWin32 0.3.382, Vortice.Direct3D11 3.9.0, xunit 2.9.3.

**Spec:** `docs/superpowers/specs/2026-12-24-arabic-game-translator-design.md`

## Global Constraints

- Primary target Windows 11 x64; Windows 10 2004+ if it costs nothing extra. App TFM `net10.0-windows10.0.22621.0`, `SupportedOSPlatformVersion` `10.0.19041.0`, `EnableWindowsTargeting=true`. Core TFM `net10.0`.
- English to Modern Standard Arabic (`>>ara<<`). All app UI text in Arabic.
- Phase 1 never injects code, modifies game files or writes the registry. Never evade or hide from anti-cheat.
- No screen content leaves the PC. The only network use is the first-run model download.
- Overlay never takes focus, mouse or keyboard from the game.
- OCR and translation run on CPU only.
- Default hotkeys: translate `Ctrl+Alt+T`, pick region `Ctrl+Alt+R`, toggle continuous `Ctrl+Alt+L`.
- Speed goals, not gates: 10 lines at 1080p under 2 s; dialogue update under 1 s after text settles; idle continuous CPU under 3%. If either time goal is missed by more than 2x on the user's PC, add a "أسرع" option.
- User data lives in `%LOCALAPPDATA%\GameTranslator`.
- The About screen credits Helsinki-NLP OPUS-MT (CC-BY-4.0), the ONNX conversion by khabouss, RapidOcrNet and PaddleOCR (Apache-2.0).

## Review Focus

1. Display scaling at 125% or 150%, or a second monitor: Arabic boxes sit exactly over the source text. (Tasks 1 and 8)
2. Text typed out letter by letter over an animated background, as in Hollow Knight: translate the settled sentence once, and never wait forever for still pixels. (Task 6)
3. Alt-Tab or closing the game while a translation is shown: the overlay disappears instead of covering the desktop. (Task 8)
4. HUD icons and noise read as text: no nonsense Arabic boxes. (Task 2)
5. Hotkey pressed again while a translation is running: it cancels, with no stale overlay appearing later. (Task 8)

## File Structure

```
game-translator/
  GameTranslator.slnx, .gitignore (bin, obj, models/, out/), README.md (Arabic)
  src/GameTranslator.Core/
    Imaging.cs            Frame, PixelRect
    Text/                 OcrLine, TextBlock, LineGrouper, SentenceSplitter, Glossary, glossary.json
    Ocr/                  ITextRecognizer, RapidTextRecognizer
    Translation/          ITranslator, MarianTokenizer, MarianTranslator, TranslationCache, ModelStore
    Pipeline/             TextPipeline, ContinuousReader, OverlayLayout
    Settings/             AppSettings, SettingsStore
  src/GameTranslator.App/ App, NativeMethods.txt, Capture/, Overlay/, Windowing/, Input/, UI/
  tests/GameTranslator.Core.Tests/
```

---

### Task 1: Capture-and-overlay prototype (GATE)

**Files:**
- Create: solution, both projects, test project, `.gitignore`
- Create: `src/GameTranslator.Core/Imaging.cs`, `Pipeline/OverlayLayout.cs`
- Create: `src/GameTranslator.App/Capture/ScreenCapture.cs`, `Overlay/OverlayWindow.xaml(.cs)`, `Windowing/FullscreenConverter.cs`, `Input/HotkeyService.cs`
- Test: `tests/GameTranslator.Core.Tests/OverlayLayoutTests.cs`

**Interfaces (produces):**
- `readonly record struct PixelRect(int X, int Y, int Width, int Height)`: physical pixels, relative to the captured monitor
- `sealed record Frame(byte[] Bgra, int Width, int Height, int Stride)` with `Frame Crop(PixelRect r)`
- `static PixelRect OverlayLayout.ToDip(PixelRect px, double scale)`
- `ScreenCapture.CaptureMonitorAsync(nint hwnd, CancellationToken ct) : Task<Frame>`: the monitor that holds `hwnd`
- `FullscreenConverter.EnsureBorderless(nint hwnd) : ConvertResult` where `enum ConvertResult { NotNeeded, Converted, Refused, NeedsAdmin }`; `RestoreAll()`
- `HotkeyService.Register(HotkeyId id, Hotkey key) : bool`; event `Pressed`; `enum HotkeyId { Translate, PickRegion, ToggleContinuous }`; `record Hotkey(bool Ctrl, bool Alt, bool Shift, string Key)`

- [ ] **Step 1:** `git init`, create the solution and projects with the TFMs above.
- [ ] **Step 2: Write failing tests**

```csharp
[Theory]
[InlineData(1.0, 300, 150, 600, 60)]
[InlineData(1.5, 200, 100, 400, 40)]
public void ToDip_divides_by_monitor_scale(double scale, int x, int y, int w, int h) =>
    Assert.Equal(new PixelRect(x, y, w, h), OverlayLayout.ToDip(new(300, 150, 600, 60), scale));

[Fact]
public void Crop_copies_only_the_requested_pixels()
{
    var f = new Frame(Enumerable.Range(0, 64).Select(i => (byte)i).ToArray(), 4, 4, 16);
    var c = f.Crop(new(1, 1, 2, 2));
    Assert.Equal((2, 2), (c.Width, c.Height));
    Assert.Equal(20, c.Bgra[0]);
    Assert.Equal(36, c.Bgra[c.Stride]);
}
```

- [ ] **Step 3:** Run `dotnet test`. Expected: FAIL, types missing. Implement, run again. Expected: PASS.
- [ ] **Step 4: `ScreenCapture`.** Windows.Graphics.Capture on the monitor item, one frame per call, `IsCursorCaptureEnabled=false`, `IsBorderRequired=false` where the API exists. Per-monitor-v2 DPI awareness in the app manifest.
- [ ] **Step 5: `OverlayWindow`.** Borderless, transparent, topmost, covers the monitor. Styles `WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_LAYERED`; `SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE)`.
- [ ] **Step 6: `FullscreenConverter`.** Exclusive mode is detected with `SHQueryUserNotificationState == QUNS_RUNNING_D3D_FULL_SCREEN`. Send Alt+Enter, wait up to 2 s, then strip the frame styles and size the window to the monitor. One attempt per game process. Remember the original style and rectangle for `RestoreAll`. Access denied returns `NeedsAdmin`.
- [ ] **Step 7: Prototype behaviour.** `Ctrl+Alt+T` converts if needed, captures, saves the PNG to `%LOCALAPPDATA%\GameTranslator\samples`, and shows a box reading `الترجمة رح تظهر هون` over the lower third. Second press hides it. The box text also shows capture time in ms and the `ConvertResult`.
- [ ] **Step 8:** `dotnet publish src/GameTranslator.App -c Release -r win-x64 --self-contained -o out/prototype`, zip, commit, send to the user.
- [ ] **Step 9: GATE, on the user's PC with Hollow Knight.** Check: box visible in windowed and fullscreen; mouse and keyboard still reach the game; saved PNG shows the game and not the box; no visible stutter. Ask the user for 5 to 10 of the saved PNGs (menu, dialogue, item description).
  - Windowed or borderless fails: stop and revisit the approach with the user.
  - Only exclusive fullscreen fails: record it, continue.

### Task 2: OCR and line grouping

**Files:** Create `Text/OcrLine.cs`, `Text/TextBlock.cs`, `Text/LineGrouper.cs`, `Ocr/ITextRecognizer.cs`, `Ocr/RapidTextRecognizer.cs`; test `LineGrouperTests.cs`, `RapidTextRecognizerTests.cs`, `Fixtures/` (rendered image plus the user's PNGs with hand-typed `.txt` transcripts)

**Interfaces (produces):**
- `record OcrLine(string Text, PixelRect Bounds, float Confidence)`
- `record TextBlock(string Text, PixelRect Bounds, int LineHeight)`
- `interface ITextRecognizer { Task<IReadOnlyList<OcrLine>> RecognizeAsync(Frame frame, CancellationToken ct); }`
- `static IReadOnlyList<TextBlock> LineGrouper.Group(IReadOnlyList<OcrLine> lines)`

- [ ] **Step 1: Write failing tests**

```csharp
static OcrLine L(string t, int x, int y, int w = 400, int h = 30, float c = .95f) => new(t, new(x, y, w, h), c);

[Fact] public void Joins_wrapped_lines_of_one_paragraph() {
    var b = Assert.Single(LineGrouper.Group([L("The bridge is out. We'll", 100, 100), L("have to go around.", 100, 136)]));
    Assert.Equal("The bridge is out. We'll have to go around.", b.Text);
    Assert.Equal(new PixelRect(100, 100, 400, 66), b.Bounds);
}
[Fact] public void Keeps_menu_items_apart() =>
    Assert.Equal(3, LineGrouper.Group([L("Continue", 100, 100, 120), L("Options", 100, 170, 110), L("Quit", 100, 240, 60)]).Count);
[Fact] public void Keeps_side_by_side_columns_apart() =>
    Assert.Equal(2, LineGrouper.Group([L("Map", 100, 100, 80), L("Inventory", 700, 100, 150)]).Count);
[Theory] [InlineData("|||", .95f)] [InlineData("12/40", .95f)] [InlineData("Qx~", .30f)] [InlineData("E", .95f)]
public void Drops_noise(string text, float conf) => Assert.Empty(LineGrouper.Group([L(text, 0, 0, 40, 30, conf)]));
```

- [ ] **Step 2:** Run, expect FAIL. Implement `Group`: join when the vertical gap is under 0.6 of the line height, heights differ by under 30%, and horizontal overlap is over 50% of the narrower line. Drop confidence under 0.5 and text with fewer than 2 consecutive Latin letters. Run, expect PASS.
- [ ] **Step 3: Failing recognizer test.** On a fixture image rendered with "Find the old key in the cellar.", the single line's text equals that string.
- [ ] **Step 4:** Implement `RapidTextRecognizer` on `RapidOcr.InitModels()` and `DetectAsync(SKBitmap, ...)`; bounds are the bounding box of `BoxPoints`, confidence the mean of `CharScores`. Run, expect PASS.
- [ ] **Step 5: Measure on the user's PNGs.** Character accuracy against the transcripts; accept at 95% on plain fonts. If below: try 2x upscaling, then PP-OCRv6 small, then the built-in Windows OCR behind the same interface. Record numbers in `docs/quality/ocr.md`.
- [ ] **Step 6:** Commit.

### Task 3: Sentence splitting, glossary and cache

**Files:** Create `Text/SentenceSplitter.cs`, `Text/Glossary.cs`, `Text/glossary.json` (embedded), `Translation/TranslationCache.cs`; one test file for each

**Interfaces (produces):**
- `static IReadOnlyList<string> SentenceSplitter.Split(string text)`
- `Glossary.LoadDefault()`; `bool TryGet(string english, out string arabic)`
- `TranslationCache(string path)`; `bool TryGet(string english, out string arabic)`; `void Add(string english, string arabic)`

- [ ] **Step 1: Write failing tests**

```csharp
[Theory]
[InlineData("Who are you? I've never seen you.", "Who are you?|I've never seen you.")]
[InlineData("Quest completed: The Lost Sword", "Quest completed|The Lost Sword")]
[InlineData("Mr. Smith paid 3.5 gold.", "Mr. Smith paid 3.5 gold.")]
[InlineData("Wait... what?", "Wait...|what?")]
[InlineData("Meet me at 10:30.", "Meet me at 10:30.")]
public void Splits(string input, string expected) => Assert.Equal(expected.Split('|'), SentenceSplitter.Split(input));

[Theory] [InlineData("Save", "حفظ")] [InlineData("LOAD", "تحميل")] [InlineData(" Quit ", "خروج")]
public void Glossary_ignores_case_and_spaces(string en, string ar) { Assert.True(Glossary.LoadDefault().TryGet(en, out var a)); Assert.Equal(ar, a); }

[Fact] public void Cache_survives_reopen_and_a_broken_last_line() {
    var p = Path.GetTempFileName();
    new TranslationCache(p).Add("Run!", "اهرب!");
    File.AppendAllText(p, "{\"en\":\"cut o");
    Assert.True(new TranslationCache(p).TryGet("Run!", out var a)); Assert.Equal("اهرب!", a);
}
```

- [ ] **Step 2:** Run, expect FAIL. Implement; the cache is an append-only JSON Lines file. The glossary starts with: Save, Load, Continue, New Game, Options, Settings, Quit, Exit, Resume, Back, Inventory, Map, Quest completed, Game Over, Yes, No, Start, Controls, Audio, Video. Run, expect PASS. Commit.

### Task 4: Offline translator

**Files:** Create `Translation/ITranslator.cs`, `MarianTokenizer.cs`, `MarianTranslator.cs`; tests `MarianTokenizerTests.cs`, `MarianTranslatorTests.cs`; `scripts/fetch-model.sh`

**Interfaces (produces):**
- `interface ITranslator { string Translate(string sentence, CancellationToken ct); }`
- `MarianTokenizer(string modelDir)`; `long[] Encode(string)`; `string Decode(IReadOnlyList<long>)`
- `MarianTranslator(string modelDir, int beams = 4) : ITranslator, IDisposable`

**Model facts (checked):** repo `khabouss/opus-mt-tc-big-en-ar-onnx`, revision `b5a4f26d632c3bfbbd38a007b4c62d193382f156`. Input ids are `>>ara<<`, then the `source.spm` pieces looked up in `vocab.json` (not the spm ids), then EOS 25897. Decoder start and pad are 61246; pad must never be generated. 6 layers, 16 heads, head size 64. The merged decoder takes `use_cache_branch`; pass false with empty pasts first, then true. Encoder pasts from the first run are kept for all later steps.

- [ ] **Step 1:** `scripts/fetch-model.sh` downloads the five files listed in Task 5 into `models/` and checks their hashes. Tests that need the model read `GT_MODEL_DIR` and fail, not skip, when `CI_MODEL=1` and it is absent.
- [ ] **Step 2: Write failing tests**

```csharp
[Fact] public void Pieces_match_sentencepiece() =>
    Assert.Equal(["▁Press", "▁E", "▁to", "▁open", "▁the", "▁door", "."], tokenizer.Pieces("Press E to open the door."));

[Theory]
[InlineData("Who are you?", "من انت؟")]
[InlineData("Quest completed", "اكتملت المهمة")]
[InlineData("He killed my brother.", "لقد قتل أخي")]
[InlineData("You don't have enough gold.", "ليس لديك ما يكفي من الذهب.")]
public void Translates(string en, string ar) => Assert.Equal(ar, translator.Translate(en, default));

[Fact] public void Stops_on_garbage() => Assert.True(translator.Translate(new string('x', 400), default).Length < 2000);
```

- [ ] **Step 3:** Run, expect FAIL. Implement the tokenizer with Microsoft.ML.Tokenizers 3.0.0 `SentencePieceTokenizer`; if it cannot load these files, write a Unigram Viterbi over the `.spm` pieces. `Pieces(string)` is `internal`.
- [ ] **Step 4:** Implement beam search: score is log-probability divided by length, stop once `beams` hypotheses finish, output cap `min(256, 3 * inputLength + 20)`, `intra_op` threads = half the logical cores (minimum 2). Run, expect PASS. Commit.

### Task 5: First-run model download

**Files:** Create `Translation/ModelStore.cs`; test `ModelStoreTests.cs`

**Interfaces (produces):** `ModelStore(string dir, HttpClient http)`; `bool IsReady`; `Task DownloadAsync(IProgress<double> progress, CancellationToken ct)`

Files, under `resolve/<revision>/`:

| Path | SHA-256 |
|---|---|
| onnx/decoder_model_merged_quantized.onnx | 33ffda492209bfca9d6d00843529a412f7de42923bec6a426c567076ba3f349c |
| onnx/encoder_model_quantized.onnx | d8b018fc4b00f97089c89c2633a05829a4a82ea1d27a9dcd376753633da86dcb |
| source.spm | 0a9b220e324e29d4fbab530747ab82968a79d5408f1b3210f0f6d812d148b7d2 |
| target.spm | db09c46631638384f2b13ccdececb1c88103f0e59c14d5def247975007e7eaac |
| vocab.json | 960481e296cda090df4cd16f1917984ae128c3faded421927c2ad295fdf5dd69 |

- [ ] **Step 1: Write failing tests** with a fake `HttpMessageHandler` and an injectable file list: `Good_files_become_ready`; `Wrong_hash_throws_and_leaves_nothing_ready`; `Cancel_leaves_IsReady_false`; `Second_run_skips_files_already_present`.
- [ ] **Step 2:** Run, expect FAIL. Implement: write to `*.part`, verify, then rename. Run, expect PASS. Commit.

### Task 6: Pipeline, continuous reader and layout

**Files:** Create `Pipeline/TextPipeline.cs`, `Pipeline/ContinuousReader.cs`; modify `Pipeline/OverlayLayout.cs`; one test file for each

**Interfaces:**
- Consumes: Tasks 2 to 4
- Produces:
  - `record TranslatedBlock(string Original, string Arabic, PixelRect Bounds, int LineHeight)`
  - `TextPipeline(ITextRecognizer, ITranslator, Glossary, TranslationCache)`; `Task<IReadOnlyList<TranslatedBlock>> RunAsync(Frame, CancellationToken)`; `IReadOnlyList<TranslatedBlock> TranslateBlocks(IReadOnlyList<TextBlock>, CancellationToken)` (used by `RunAsync` and by the reader, so OCR never runs twice)
  - `ContinuousReader(TextPipeline, ITextRecognizer)`; `Task<IReadOnlyList<TranslatedBlock>?> TickAsync(Frame, TimeSpan now, CancellationToken)`: null means "no change", empty means "clear the overlay"
  - `static FitResult OverlayLayout.Fit(PixelRect box, int lineHeight, double minFont, Func<double, double> heightAtFont)` with `record FitResult(double FontSize, double Height)`

- [ ] **Step 1: Failing pipeline tests** with fakes: glossary is used before the translator; a repeated sentence calls the translator once; `"Who are you? Run!"` gives both translations joined by one space; a translator exception on one block still returns the others.
- [ ] **Step 2: Failing reader tests** with scripted frames and OCR results, ticking every 330 ms:
  - `Identical_frames_run_ocr_once`
  - `Typewriter_text_translates_once_when_settled`: "Hi", "Higher be", "Higher beings", "Higher beings" yields exactly one translation, "Higher beings"
  - `Animated_background_still_translates`: pixels differ on every tick, OCR text constant, result within 1.5 s
  - `Text_gone_returns_empty`
- [ ] **Step 3: Failing layout tests.** Arabic that fits keeps the font at 0.8 of the line height; longer text shrinks it down to `minFont` 14; beyond that the height grows and the width stays.
- [ ] **Step 4:** Implement. The reader compares a 64x64 greyscale thumbnail; when the image has been still for one tick it runs OCR once and emits; when the image keeps moving for 1 s it runs OCR on every tick and emits once two consecutive texts match. Text equal to the last emitted text returns null. Run, expect PASS. Commit.

### Task 7: Settings, tray and first run

**Files:** Create `Settings/AppSettings.cs`, `Settings/SettingsStore.cs`, `App/UI/TrayIcon.cs`, `UI/SettingsWindow.xaml(.cs)`, `UI/FirstRunWindow.xaml(.cs)`; test `SettingsStoreTests.cs`

**Interfaces (produces):** `record AppSettings(Hotkey Translate, Hotkey PickRegion, Hotkey ToggleContinuous, double FontScale, double BackgroundOpacity, Dictionary<string, PixelRect> Regions)` with `Default` (`FontScale` 1.0, `BackgroundOpacity` 0.8); `SettingsStore(string path)` with `Load()` and `Save(AppSettings)`. Region key: exe file name in lower case plus `@WxH`.

- [ ] **Step 1: Failing tests:** save and load round-trips; a missing or corrupt file gives `Default`; the same game at another resolution does not reuse a region. Implement, expect PASS.
- [ ] **Step 2: Tray** (`System.Windows.Forms.NotifyIcon`): ترجم الشاشة، الترجمة المستمرة، حدد مربع الحوار، الإعدادات، حول، خروج. A second launch only shows the running copy.
- [ ] **Step 3: First run:** download with progress and retry, plus this notice: `التطبيق بيقرأ صورة الشاشة بس وما بيلمس ملفات اللعبة. ما بنقدر نضمن كيف بتتعامل معه أنظمة منع الغش بألعاب الأونلاين.`
- [ ] **Step 4: Settings:** right-to-left layout; a hotkey that fails to register is named, with a request for another one.
- [ ] **Step 5:** `dotnet build` with zero warnings. Commit.

### Task 8: On-demand translation

**Files:** Create `App/TranslateController.cs`; modify `Overlay/OverlayWindow`; create `Core/Pipeline/TranslateSession.cs`; test `TranslateSessionTests.cs`

**Interfaces (produces):** `TranslateSession(Func<nint, CancellationToken, Task<IReadOnlyList<TranslatedBlock>>> run)`; `Task PressAsync(nint window)`; `void ForegroundChanged(nint window)`; events `Show(IReadOnlyList<TranslatedBlock>)`, `Hide`, `Message(string)`

- [ ] **Step 1: Failing tests:** press shows and press again hides; press during a run cancels it and `Show` never fires; foreground change while shown fires `Hide`; foreground change during a run cancels it; an empty result sends `ما لقيت نص`. Implement, expect PASS.
- [ ] **Step 2: Overlay rendering:** one rounded box for each block, `FlowDirection=RightToLeft`, font Segoe UI, background black at `BackgroundOpacity`, sized with `OverlayLayout.Fit` and placed with `ToDip`. English names and numbers inside Arabic are left to WPF bidi.
- [ ] **Step 3: Wire the controller:** hotkey, `EnsureBorderless`, capture, pipeline, session. `Refused` shows `اللعبة ما قبلت التحويل. اختار Borderless من إعدادات اللعبة.`; `NeedsAdmin` shows `اللعبة شغالة كمسؤول. شغّل التطبيق كمسؤول كمان.` Messages disappear after 3 s. `RestoreAll` runs on exit.
- [ ] **Step 4:** Publish, commit, send to the user. **User check:** Hollow Knight menu and dialogue, plus one ordinary program, at 100% and 150% scaling: boxes line up, Arabic is joined and right-to-left, the mouse passes through, Alt-Tab hides it.

### Task 9: Continuous translation

**Files:** Create `App/Overlay/RegionPicker.xaml(.cs)`, `App/ContinuousController.cs`

**Interfaces:** consumes `ContinuousReader`, `SettingsStore`, `ScreenCapture`, `OverlayWindow`

- [ ] **Step 1: Region picker:** dims a still capture of the screen, drag to select, Esc cancels, minimum 80x30 px, saved under the region key. It takes focus only while picking and returns it to the game.
- [ ] **Step 2: Controller:** ticks every 330 ms, never overlapping; pauses while the game is not in the foreground; the overlay sits on the region itself. With no saved region, `Ctrl+Alt+L` opens the picker.
- [ ] **Step 3:** Publish, commit, send to the user. **User check:** one Hollow Knight conversation from start to end; CPU in Task Manager with the text still.

### Task 10: Quality check and release

**Files:** Create `docs/quality/sentences.txt` (50 original game-style lines: menus, quests, dialogue, item text), `docs/quality/results.md`, `README.md`

- [ ] **Step 1:** A test translates all 50 through the pipeline: none empty, none without Arabic letters. Write the table to `results.md`.
- [ ] **Step 2: User judges** each line; accept at 40 of 50 understandable and correct. Bad short phrases go to the glossary.
- [ ] **Step 3:** The app logs OCR, translation and total time (numbers only, no text) to a local file. Compare with the speed goals on the user's PC and apply the 2x rule.
- [ ] **Step 4: Final user matrix:** windowed game, borderless game, exclusive fullscreen game, ordinary program. For each: translation shows, mouse passes through, hide works. A game that refuses both conversion and its own Borderless option is listed in the README as unsupported.
- [ ] **Step 5:** README in Arabic, final zip, commit, send.
