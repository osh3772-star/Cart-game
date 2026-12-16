'use strict';
// Phone controller extras, loaded before the page's own script (index.html, controller.html).
//  - Language: Korean or Japanese. Japanese when the phone's language list puts Japanese before Korean (or lists
//    neither and the phone's time zone is Japan's), otherwise Korean. The 日本語 / 한국어 chip in the top bar switches
//    it and the choice is kept (localStorage c03.lang). No address lookup: the page only talks to the game.
//  - Waiting room: while the game's waiting room is open it sends {"type":"lobby","slot","seat","driver","cool"}
//    about five times a second, and this page shows that character's six interaction buttons over the controls.
//    A tap sends {"type":"emote","key":0..5}. The next race "state" message hides the panel again.
//    Key order and meaning follow Assets/KartOnline/Runtime/LobbyEmotes.cs (keep both tables in the same order).
const Pad = (() => {
  const TEXT = {
    ko: {
      title: 'ちいカート 컨트롤러', connecting: '연결 중…', connected: '휴대폰 {0} 연결됨', lost: '끊김 · 다시 연결 중',
      tilt: '틸트 켜기', invert: '조향 반전', fullscreen: '전체화면', windowed: '창 모드', wheelHint: '드래그로 조향', wheel: '핸들',
      drift: '드리프트', lookback: '뒤 보기', center: '중앙 리셋', item: '아이템', rolling: '뽑는 중…', brake: '브레이크', accel: '가속',
      turn: '휴대폰을 가로로 돌려 주세요<br>핸들처럼 기울이면 조향됩니다', switchTo: '日本語',
      lobby: '대기방', seat: 'P{0} · {1}', noSeat: '자리를 기다리는 중', noSeatNote: '로컬은 PC에서 자리를 선택하세요. 온라인은 방장 PC에서만 추가 참가할 수 있어요.',
      racing: '레이스 진행 중', racingNote: '이 판이 끝나면 다음 판부터 참가할 수 있어요. 폰 2대째부터는 방장 PC에서만 운전석이 생겨요',
      fullTitle: '자리가 가득 찼습니다', fullBody: '네 대의 컨트롤러가 모두 연결 중입니다. 쓰지 않는 폰의 연결을 끊고 다시 시도해 주세요.', retry: '다시 시도',
      hint: '누르면 모두의 화면에서 캐릭터가 움직이고, PC 스피커로 목소리가 나와요',
      soon: '레이스가 시작되면 컨트롤러로 바뀝니다',
      items: { dash: '대시', bubble: '버블', honey: '꿀', balloon: '물풍선', rocket: '로켓 사탕', cloud: '먹구름', tripledash: '트리플 대시', sasumata: '사스마타', staff: '토벌봉' },
      names: ['치이카와', '하치와레', '우사기', '모몽가', '시사'],
    },
    ja: {
      title: 'ちいカート コントローラー', connecting: '接続中…', connected: 'スマホ{0} 接続済み', lost: '切断 · 再接続中',
      tilt: '傾きをオン', invert: 'ハンドル反転', fullscreen: '全画面', windowed: 'ウィンドウ', wheelHint: 'ドラッグで操作', wheel: 'ハンドル',
      drift: 'ドリフト', lookback: 'うしろを見る', center: '中央リセット', item: 'アイテム', rolling: '抽選中…', brake: 'ブレーキ', accel: 'アクセル',
      turn: 'スマホを横向きにしてください<br>ハンドルのように傾けると曲がります', switchTo: '한국어',
      lobby: 'ロビー', seat: 'P{0} · {1}', noSeat: '空き席を待っています', noSeatNote: 'ローカルではPCで席を選んでください。オンラインの追加参加はホストPCのみです。',
      racing: 'レース進行中', racingNote: 'このレースが終われば、次のレースから参加できます。2台目以降のスマホはホストPCでのみ運転席が割り当てられます',
      fullTitle: '席が満席です', fullBody: 'コントローラーが4台すべて接続中です。使用していないスマホの接続を切ってから再試行してください。', retry: '再試行',
      hint: '押すとみんなの画面でキャラクターが動き、PCのスピーカーから声が出ます',
      soon: 'レースが始まるとコントローラーに切り替わります',
      items: { dash: 'ダッシュ', bubble: 'バブル', honey: 'はちみつ', balloon: '水風船', rocket: 'ロケットキャンディ', cloud: '雨雲', tripledash: 'トリプルダッシュ', sasumata: 'さすまた', staff: '討伐棒' },
      names: ['ちいかわ', 'ハチワレ', 'うさぎ', 'モモンガ', 'シーサー'],
    },
  };
  // [driver][key] = { ko: [label, line], ja: [label, line] }. Lines in parentheses are actions, not spoken lines.
  // Japanese lines are the original lines; Korean ones follow the Korean dub where it was confirmed.
  const K = (koLabel, koLine, jaLabel, jaLine) => ({ ko: [koLabel, koLine], ja: [jaLabel, jaLine] });
  const KEYS = [
    [K('인사', '응!', 'あいさつ', 'フッ！'), K('기쁨', '와아~!', 'よろこび', 'ふふっ！'), K('놀람', '으아?!', 'おどろき', 'うわっ！'),
     K('거부', '싫어! 싫어! 싫어!', 'イヤイヤ', 'イヤ！イヤ！イヤ！'), K('울먹임', '으으응…', '泣き顔', 'わあ……あ……'), K('먹방 흉내', '(볼 빵빵)', 'もぐもぐ', '(ほっぺぷくぷく)')],
    [K('인사', '좋은 아침!', 'あいさつ', 'こんにちはー!'), K('기쁨', '최고야!', 'よろこび', 'イェーイ!'), K('놀람', '그거잖아!?', 'おどろき', 'ってコト!?'),
     K('흐뭇', '(흐뭇)', 'にっこり', '(にっこり)'), K('어떻게든 돼라', '어떻게든 되어라!', 'なんとかなれ', 'なんとかなれーッ!!'), K('사진 찍기', '찍을게요~!', '写真', '撮りまーす!')],
    [K('인사', '야하!', 'あいさつ', 'ヤハ!'), K('기쁨', '야하아~!', 'よろこび', 'プルルルルル!'), K('놀람', '하아?', 'おどろき', 'ハァ?'),
     K('도발', '하아?', 'ちょうはつ', 'ハァ?'), K('기합', '이야하!', '気合い', 'ウラ!'), K('랩', '(랩 타임)', 'ラップ', '(ラップタイム)')],
    [K('인사', '날 봐~!', 'あいさつ', 'み〜て〜'), K('기쁨', '츳, 츳♪', 'よろこび', 'キラッ♪'), K('칭얼', '나 위로해 줘!', 'ぐずる', '慰めろ!'),
     K('명령', '감싸봐!', 'めいれい', 'くるんでみろ!'), K('칭찬해', '날 보고 칭찬해라', 'ほめろ', '見て褒めろッ'), K('활공 자랑', '(활공!)', '滑空', '(滑空!)')],
    [K('부르기', '저기요!', 'あいさつ', 'お疲れ様でーす！'), K('기쁨', '열심히 했거든요!', 'よろこび', '頑張りました！'), K('놀람', '뜨거워!', 'おどろき', '聞いてないです！'),
     K('대답', '네!', 'お返事', 'はーい！'), K('잘 먹었습니다', '맛있게 잘 먹었습니다!', 'お師匠', 'お師匠！'), K('라멘 사랑', '로의 라멘 너무너무 좋아해요!', 'ラーメン', '郎のラーメンが好きなんです！')],
  ];
  const COOLDOWN = 1.5;

  function detect() {
    const saved = localStorage.getItem('c03.lang');
    if (saved === 'ko' || saved === 'ja') return saved;
    const list = navigator.languages && navigator.languages.length ? navigator.languages : [navigator.language || ''];
    for (const l of list) {
      const tag = String(l).toLowerCase();
      if (tag.startsWith('ja')) return 'ja';
      if (tag.startsWith('ko')) return 'ko';
    }
    try { if (Intl.DateTimeFormat().resolvedOptions().timeZone === 'Asia/Tokyo') return 'ja'; } catch { }
    return 'ko';
  }

  let lang = detect();
  const listeners = [];
  const t = (key, ...args) => String(TEXT[lang][key] ?? key).replace(/\{(\d)\}/g, (_, i) => args[+i] ?? '');
  const byId = id => document.getElementById(id);
  const setText = (sel, text) => { const el = document.querySelector(sel); if (el) el.textContent = text; };

  function applyStatic() {
    document.documentElement.lang = lang;
    document.title = t('title');
    setText('#sensor', t('tilt')); setText('#invert', t('invert')); setText('#wheelHint', t('wheelHint'));
    setText('#drift .label', t('drift')); setText('#lookback .label', t('lookback')); setText('#center .label', t('center'));
    setText('#brake .label', t('brake')); setText('#accel .label', t('accel'));
    const wheel = byId('wheel'); if (wheel) wheel.alt = t('wheel');
    const turn = byId('turn'); if (turn) turn.innerHTML = t('turn');
    setText('#lang', t('switchTo'));
  }

  // ------------------------------------------------------------------ waiting-room panel
  const css = `
  #lobby { position: fixed; z-index: 4; left: max(12px, env(safe-area-inset-left)); right: max(12px, env(safe-area-inset-right));
    top: calc(var(--barB, 52px) + 8px); bottom: max(10px, env(safe-area-inset-bottom)); display: flex; flex-direction: column; gap: 8px;
    padding: 10px 12px; border-radius: 20px; background: rgba(255, 246, 230, .93); box-shadow: 0 4px 14px rgba(107, 74, 58, .18); }
  #lobby[hidden], #lobby [hidden] { display: none !important; }
  body.lobby .imgbtn, body.lobby #wheelBox { visibility: hidden; }
  body.lobby #turn { display: none !important; }
  .lb-head { display: flex; align-items: baseline; gap: 10px; flex: none; }
  .lb-title { font-size: 18px; font-weight: 800; }
  .lb-seat { font-size: 14px; font-weight: 700; color: #3c8f7a; }
  .lb-grid { flex: 1; min-height: 0; display: grid; grid-template-columns: repeat(3, 1fr); grid-template-rows: repeat(2, 1fr); gap: 8px; }
  @media (orientation: portrait) { .lb-grid { grid-template-columns: repeat(2, 1fr); grid-template-rows: repeat(3, 1fr); } }
  .lb-key { position: relative; overflow: hidden; border: 0; border-radius: 16px; padding: 6px 8px; background: #fff; color: var(--ink, #6B4A3A);
    font: inherit; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 2px; touch-action: manipulation;
    box-shadow: 0 3px 0 rgba(107, 74, 58, .18); transition: transform .06s, box-shadow .06s, opacity .15s; }
  .lb-key.own { background: #ffe9bd; }
  .lb-key.hit { transform: translateY(3px) scale(.97); box-shadow: 0 0 0 rgba(107, 74, 58, .18); }
  .lb-key .lb-num { position: absolute; left: 10px; top: 6px; font-size: 11px; font-weight: 700; opacity: .5; }
  .lb-key .lb-label { font-size: clamp(15px, 5.2vmin, 24px); font-weight: 800; line-height: 1.15; text-align: center; }
  .lb-key .lb-line { font-size: clamp(11px, 3.4vmin, 15px); font-weight: 600; opacity: .7; text-align: center; line-height: 1.2; }
  .lb-key .lb-cool { position: absolute; left: 10px; right: 10px; bottom: 6px; height: 4px; border-radius: 2px; background: #9fd8bf;
    transform-origin: left; transform: scaleX(var(--cool, 0)); }
  #lobby.cooling .lb-key { opacity: .55; }
  .lb-wait { flex: 1; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 6px; text-align: center; font-weight: 700; }
  .lb-wait small { font-weight: 600; opacity: .7; }
  .lb-note { flex: none; font-size: 12px; font-weight: 600; opacity: .7; text-align: center; }`;
  const style = document.createElement('style'); style.textContent = css; document.head.appendChild(style);

  const panel = document.createElement('div');
  panel.id = 'lobby'; panel.hidden = true;
  panel.innerHTML = '<div class="lb-head"><span class="lb-title"></span><span class="lb-seat"></span></div>' +
    '<div class="lb-grid"></div><div class="lb-wait" hidden><span class="lb-wait-title"></span><small></small></div><div class="lb-note"></div>';
  document.body.appendChild(panel);
  const grid = panel.querySelector('.lb-grid'), wait = panel.querySelector('.lb-wait');
  const keys = [];
  for (let k = 0; k < 6; k++) {
    const b = document.createElement('button');
    b.className = 'lb-key' + (k >= 4 ? ' own' : '');
    b.innerHTML = `<span class="lb-num">${k + 1}</span><span class="lb-label"></span><span class="lb-line"></span><span class="lb-cool"></span>`;
    b.addEventListener('pointerdown', e => { e.preventDefault(); press(k, b); });
    b.addEventListener('contextmenu', e => e.preventDefault());
    grid.appendChild(b); keys.push(b);
  }

  let send = null, driver = null, seat = 0, coolUntil = 0, racing = false;
  function press(k, b) {
    if (driver == null || driver < 0 || performance.now() < coolUntil) return;
    coolUntil = performance.now() + COOLDOWN * 1000;
    navigator.vibrate?.(15);
    b.classList.add('hit'); setTimeout(() => b.classList.remove('hit'), 120);
    send?.({ type: 'emote', key: k });
  }

  function render() {
    const T = TEXT[lang];
    panel.querySelector('.lb-title').textContent = t('lobby');
    panel.querySelector('.lb-note').textContent = driver >= 0 ? t('hint') + ' · ' + t('soon') : racing ? t('racingNote') : t('noSeatNote');
    const has = driver != null && driver >= 0;
    grid.hidden = !has; wait.hidden = has;
    panel.querySelector('.lb-seat').textContent = has ? t('seat', seat, T.names[driver] || '') : '';
    panel.querySelector('.lb-wait-title').textContent = racing ? t('racing') : t('noSeat');
    wait.querySelector('small').textContent = racing ? t('racingNote') : t('noSeatNote');
    if (!has) return;
    const row = KEYS[driver] || KEYS[0];
    keys.forEach((b, k) => {
      const [label, line] = row[k][lang];
      b.querySelector('.lb-label').textContent = label;
      b.querySelector('.lb-line').textContent = line;
    });
  }

  function tick() {
    if (!panel.hidden) {
      const left = Math.max(0, coolUntil - performance.now()) / (COOLDOWN * 1000);
      grid.style.setProperty('--cool', left.toFixed(3));
      panel.classList.toggle('cooling', left > 0);
    }
    requestAnimationFrame(tick);
  }
  requestAnimationFrame(tick);

  const lobby = {
    bind(fn) { send = fn; },
    show(m) {
      const d = typeof m.driver === 'number' ? m.driver : -1;
      const r = !!m.racing;   // joined mid-race with no seat: waiting panel, race-in-progress note
      if (panel.hidden) { panel.hidden = false; document.body.classList.add('lobby'); window.dispatchEvent(new Event('resize')); }
      if (d !== driver || m.seat !== seat || r !== racing) { driver = d; seat = m.seat; racing = r; render(); }
      if (m.cool > 0) coolUntil = Math.max(coolUntil, performance.now() + m.cool * 1000);
    },
    hide() {
      if (panel.hidden) return;
      panel.hidden = true; document.body.classList.remove('lobby'); driver = null; racing = false;
    },
  };

  // ------------------------------------------------------------------ language chip
  const chip = document.createElement('button');
  chip.className = 'chip'; chip.id = 'lang';
  chip.addEventListener('click', () => {
    lang = lang === 'ja' ? 'ko' : 'ja';
    localStorage.setItem('c03.lang', lang);
    applyStatic(); render();
    listeners.forEach(f => f());
  });
  byId('bar')?.appendChild(chip);
  applyStatic();

  return {
    get lang() { return lang; },
    t,
    item: name => TEXT[lang].items[name] || t('item'),
    onChange: fn => listeners.push(fn),
    lobby,
  };
})();
