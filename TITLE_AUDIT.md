# Title-screen text-overflow & component-ratio audit (2026-12-15)

Worktree `design-wt-t1audit`, base `gauntlet-fix-design` @ `495e2b5`. Screen 1280×720.
Scope touched: `Assets/Game/Runtime/MainMenu.cs` `DrawTitleScreen()` only (2 size fixes, JA only). No design/color/layout-intent changes; KO rendering unchanged everywhere.

## Method (real measurement)

- Temporary editor script `Assets/Editor/TitleMeasure.cs` (deleted after use; **not** in the commit), run via Unity 6000.3.29f1 batchmode: `-batchmode -nographics -quit -executeMethod TitleMeasure.Run`.
- Style built exactly like `GameUi.Text` (`Assets/Game/Runtime/GameUi.cs:734`): base `GUI.skin.label`, `wordWrap=false`, `clipping=Overflow`, `fontSize` = element size, `fontStyle=Bold` (every title element passes `bold=true`), width = `style.CalcSize(new GUIContent(text)).x`. Skin label padding measured 0, so CalcSize width = glyph advance width.
- KO font: `Resources/Fonts/Jua-Regular` (the display font). All title elements go through `Text`/`Chip`/`ButtonEx`/`OutlinedText` → display font; `BodyText` (Gowun Dodum) is not used on the title screen. Jua `HasCharacter` for `★ › · 한` all true.
- JA font: `Font.CreateDynamicFontFromOSFont(<same list as GameUi.JaFont>, 32)`. **Caveat:** in this Linux editor the list resolves via fontconfig to an installed CJK face (`fc-match` → `NotoSansCJK-Regular.ttc`; a `YuGothicUI.ttf` is also installed but fontconfig best-match is Noto). `HasCharacter('あ'/'한'/kanji)` = true, so JA was measured with a real CJK font — but its exact metrics are the Linux-resolved face, not Windows Yu Gothic UI. Kana/kanji advances are 1em fullwidth in both, so the verdicts are expected to carry over; the ribbon overflow margin (−81px) is far larger than any plausible face difference, the pill margin (−9.8px at size 14) is the tightest JA call.
- Each element also measured at size−1/−2/−3 for fix decisions. `Application.version` in editor = `1.0` = `bundleVersion: 1.0` (`ProjectSettings/ProjectSettings.asset`), used for the version chip.
- Containers are the actual rects passed in `DrawTitleScreen` at W=1280, H=720.

## Part A — text widths

| Element | String / lang | Size | Measured px | Container px | Verdict | Fix |
|---|---|---|---|---|---|---|
| Ribbon (inner rect) | ★  11개 동화 코스 · 4인 로컬 · 온라인 & 휴대폰 핸들  ★ / KO | 13 | 321.52 | 354.24 | OK (slack 32.72) | none |
| Ribbon (inner rect) | ★  11の絵本コース · 4人ローカル · オンライン＆スマホハンドル  ★ / JA | 13 | 435.48 | 354.24 | **OVERFLOW −81.24** | JA size 13→10 (337.79px, slack 16.45); 12→405.34 ✗, 11→371.57 ✗ |
| Top-left pill | 첫 초원 서킷 / KO (course01) | 14 | 72.32 | 170 | OK | none |
| Top-left pill | はじまりの草原サーキット / JA (course01) | 14 | 179.76 | 170 | **OVERFLOW −9.76** | JA size 14→13 (166.93px, slack 3.07) |
| Top-left pill | 호숫가 순환로 / KO (course02) | 14 | 80.35 | 170 | OK | none |
| Top-left pill | 湖畔サーキット / JA (course02) | 14 | 104.87 | 170 | OK | none |
| Top-left pill | 숲속 보물찾기 / KO (course03) | 14 | 79.69 | 170 | OK | none |
| Top-left pill | 森の宝探し / JA (course03) | 14 | 74.91 | 170 | OK | none |
| Top-left pill | 개울가 마을 / KO (course04) | 14 | 67.75 | 170 | OK | none |
| Top-left pill | 小川の村 / JA (course04) | 14 | 59.93 | 170 | OK | none |
| Top-left pill | 지하 감옥 / KO (course05) | 14 | 54.52 | 170 | OK | none |
| Top-left pill | 地下牢 / JA (course05) | 14 | 44.95 | 170 | OK | none |
| Top-left pill | 한낮의 책장터 / KO (course06) | 14 | 81.56 | 170 | OK | none |
| Top-left pill | 昼下がりの本市場 / JA (course06) | 14 | 119.85 | 170 | OK | none |
| Top-left pill | 노을빛 라이브 / KO (course07) | 14 | 78.53 | 170 | OK | none |
| Top-left pill | 夕焼けライブ / JA (course07) | 14 | 89.89 | 170 | OK | none |
| Top-left pill | 구름 위 하늘정원 / KO (course08) — widest KO | 14 | 96.15 | 170 | OK | none |
| Top-left pill | 雲の上の空中庭園 / JA (course08) | 14 | 119.85 | 170 | OK | none |
| Top-left pill | 노을 초원 언덕 / KO (course09) | 14 | 84.33 | 170 | OK | none |
| Top-left pill | 夕暮れの草原の丘 / JA (course09) | 14 | 119.85 | 170 | OK | none |
| Top-left pill | 깊은 숲의 공터 / KO (course10) | 14 | 84.10 | 170 | OK | none |
| Top-left pill | 深い森の空き地 / JA (course10) | 14 | 104.87 | 170 | OK | none |
| Top-left pill | 인어섬 파도길 / KO (course11) | 14 | 79.13 | 170 | OK | none |
| Top-left pill | 人魚島の波道 / JA (course11) | 14 | 89.89 | 170 | OK | none |
| Icon caption | 종합 도감 / KO | 11 | 43.42 | 84 | OK | none |
| Icon caption | 総合図鑑 / JA | 11 | 47.09 | 84 | OK | none |
| Icon caption | 조작법 / KO | 11 | 29.60 | 84 | OK | none |
| Icon caption | 操作方法 / JA | 11 | 47.09 | 84 | OK | none |
| Icon caption | 사운드 / KO | 11 | 29.05 | 84 | OK | none |
| Icon caption | サウンド / JA | 11 | 47.09 | 84 | OK | none |
| Icon caption | 음소거 / KO | 11 | 29.06 | 84 | OK | none |
| Icon caption | ミュート / JA | 11 | 47.09 | 84 | OK | none |
| Icon caption | 종료 / KO | 11 | 18.87 | 84 | OK | none |
| Icon caption | 終了 / JA | 11 | 23.55 | 84 | OK | none |
| Bottom-left number | 11 / KO (= course count) | 26 | 25.01 | 140 | OK | none |
| Bottom-left number | 11 / JA | 26 | 34.32 | 140 | OK | none |
| Bottom-left label | 동화 코스 / KO | 13 | 50.27 | 150 | OK | none |
| Bottom-left label | 絵本コース / JA | 13 | 69.56 | 150 | OK | none |
| Bottom-left racers | 최대 4인 레이서 / KO | 13 | 87.10 | 196 | OK | none |
| Bottom-left racers | 最大4人レーサー / JA | 13 | 105.95 | 196 | OK | none |
| Bottom-right label | 플레이 모드 / KO | 12 | 56.55 | 160 | OK | none |
| Bottom-right label | モード / JA | 12 | 38.53 | 160 | OK | none |
| Bottom-right version chip | Ver 1.0 / KO+JA (Application.version) | 11 | 39.80 | 80 | OK | none |
| Bottom-right mode chip | 싱글 / KO | 11 | 18.78 | 94 | OK | none |
| Bottom-right mode chip | シングル / JA | 11 | 47.09 | 94 | OK | none |
| Bottom-right mode chip | 로컬 멀티 / KO | 11 | 42.43 | 94 | OK | none |
| Bottom-right mode chip | ローカル / JA | 11 | 47.09 | 94 | OK | none |
| Bottom-right mode chip | 온라인 멀티 / KO | 11 | 52.32 | 94 | OK | none |
| Bottom-right mode chip | オンライン / JA | 11 | 58.86 | 94 | OK | none |
| Bottom-right mode chip | 타임 어택 / KO | 11 | 42.97 | 94 | OK | none |
| Bottom-right mode chip | タイムアタック / JA | 11 | 82.39 | 94 | OK (slack 11.61) | none |
| CTA button face | 시작하기   › / KO | 27 | 134.04 | 324 (=336−12 ButtonEx insets, scale 1.0) | OK | none |
| CTA button face | はじめる   › / JA | 27 | 151.19 | 324 | OK | none |
| Bottom hint (OutlinedText) | 아무 키나 누르거나 클릭하여 모드 선택으로 이동하세요  ·  PRESS ANY KEY / KO | 13 | 423.85 | 1280 | OK | none |
| Bottom hint (OutlinedText) | いずれかのキーを押すかクリックしてモード選択へ  ·  PRESS ANY KEY / JA | 13 | 448.85 | 1280 | OK | none |

Notes:

- Every KO element fits at its current size; the tightest KO slack is the ribbon (32.72px). No KO size was changed.
- `OutlinedText` captions/hint draw offsets of ±1.6/±1.8px; worst case ink width = measured + 3.2px (captions, max 50.29px) / +3.6px (hint, max 452.45px) — still well inside containers.
- Widest pill names: KO `구름 위 하늘정원` (course08) 96.15px; JA `はじまりの草原サーキット` (course01) 179.76px — the only pill overflow.

## Part A fixes applied (2, both JA-only size steps per protocol)

1. **Ribbon text, JA**: 435.48px > 354.24px at size 13 → size 10 (steps: 12→405.34 ✗, 11→371.57 ✗, 10→337.79 ✓ slack 16.45 ≥ 2). Implemented as `GameLoc.IsJa ? 10 : 13` in the `DrawRibbon` call; KO stays 13 (321.52px, untouched).
2. **Top-left pill course name, JA**: 179.76px > 170px at size 14 → size 13 (166.93px, slack 3.07 ≥ 2). Implemented as `GameLoc.IsJa ? 13 : 14`; KO stays 14.

## Part B — component ratios (from code constants + measured texture size)

| Item | Value | Check |
|---|---|---|
| Logo rect | 590 × 253.52 (`590*440/1024` = 253.515625), x=345, y=`logoY`=38+bob (±5) | — |
| Ribbon rect | (394, logoY+236, 492, 52), center x=640 | centered ✓ |
| Art rect (code-computed) | scale=(598−334)/((0.86−0.36)×840)=0.628571; rect = **(242.86, 143.92, 754.29, 528.00)** for the 1200×840 texture (script-measured from the imported texture) | **equals confirmed baseline (242.86,143.92,754.29,528); deviation 0.00** ✓ |
| Logo height : art height : bottom panel height | 253.52 : 528 : 68 (= 3.73 : 7.76 : 1; logo/art = 0.480) | baseline values, no deviation |
| Art width / 1280 | 754.29/1280 = **58.93%** | — |
| Art height / 720 | 528/720 = **73.33%** | — |
| Left panel (24,602,428,68) vs right panel (828,602,428,68) | left margin 24 = right margin 1280−828−428 = 24; widths 428 = 428; same y/height; inter-panel gap 376 | symmetric ✓ |
| CTA center x | scale 1.0: rect x 472.00–808.00, center **640.00**; scale 1.035: 466.12–813.88, center **640.00** | deviation 0 at both scales ✓ |
| CTA↔panel gaps | scale 1.0: left 472−452=**20.00**, right 828−808=**20.00**; scale 1.035: left **14.12**, right **14.12** | symmetric, no overlap (min gap 14.12px) ✓ |

No Part B deviation found; nothing restored/changed.

## Verification

- Measurement script removed (`Assets/Editor/TitleMeasure.cs` + `.meta`, scratch `TitleMeasureResults.txt`) before commit.
- Compile check after fixes: Unity batchmode `-quit` import/compile — CS errors must be 0 (see commit-run log; no project-wide build-check script is discoverable for this title code — the `Tools/*.ps1` flows are Windows/Blender course rebuilds unrelated to this change).
