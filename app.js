import { parse, url, webUrl, intl, autoSms, shortcutUrl, isYes, isNo, norm, digits, findContact } from './commands.js';

const $ = id => document.getElementById(id);
const KEY = 'ordo-v1';
const PREVIEW = 'preview' in document.documentElement.dataset; // نسخة التجربة جوّا Claude
const db = Object.assign({ contacts: [], notes: [], custom: [], apps: [], timer: 0, set: {} }, load());
db.set = Object.assign({ auto: true, loop: true, speak: true, cc: '', callShortcut: false, msgShortcut: false, direct: true }, db.set);

// مفتاح بيميّز رابط Siri تبعك عن أي رابط تاني
db.key ||= [...crypto.getRandomValues(new Uint8Array(9))].map(b => b.toString(36)).join('');
let undo = null;

function load() { try { return JSON.parse(localStorage.getItem(KEY)) || {}; } catch { return {}; } }
function save() { try { localStorage.setItem(KEY, JSON.stringify(db)); } catch { $('setupMsg').textContent = 'التخزين مسكّر على هاد المتصفح، والبيانات ما رح تنحفظ.'; } draw(); }
const el = (tag, props = {}, ...kids) => { const n = Object.assign(document.createElement(tag), props); n.append(...kids); return n; };

/* ————— الصوت: سماع ————— */
const SR = window.SpeechRecognition || window.webkitSpeechRecognition;
let rec = null, active = false, speaking = false, silent = 0, broken = 0, pending = null;

function face(state, label) {
  $('mic').className = 'mouth' + (state ? ' ' + state : '');
  $('mic').textContent = label;
}
function rest() { face('', 'المس واحكي'); }

function listen() {
  if (!SR) return noMic();
  if (rec || speaking || !active || document.hidden) return;
  const r = rec = new SR(), t0 = Date.now();
  let said = '', failed = '', settle = 0;
  // ما بنستنى سفاري يقرر إن الكلام خلص: لما النص يثبت لحظة، بننفّذ
  const finish = () => { if (rec !== r || !said) return; clearTimeout(settle); hush(); silent = broken = 0; handle(said); };
  r.lang = 'ar-SA'; r.interimResults = true; r.continuous = false; r.maxAlternatives = 1;
  r.onstart = () => face('on', 'سامعك');
  r.onresult = e => {
    said = [...e.results].map(x => x[0].transcript).join(' ').trim();
    heard(said, true);
    clearTimeout(settle);
    if (e.results[e.results.length - 1].isFinal) return finish();
    settle = setTimeout(finish, patience(said));
  };
  r.onerror = e => { failed = e.error; };
  r.onend = () => {
    clearTimeout(settle);
    if (rec !== r) return;
    rec = null;
    if (said) { silent = broken = 0; return handle(said); }
    if (failed === 'not-allowed' || failed === 'service-not-allowed' || failed === 'audio-capture') return noMic(failed);
    if (!active) return rest();
    if (Date.now() - t0 < 700 && ++broken >= 3) return noMic();
    if (++silent >= 5) { active = false; return rest(); }
    setTimeout(listen, 250);
  };
  try { r.start(); } catch { rec = null; noMic(); }
}
// أمر واضح بينفّذ بسرعة، والكلام الحر (رسالة، ملاحظة) بياخد وقت أطول شوي
function patience(said) {
  if (pending) return ['text', 'q', 'num'].includes(pending.need) ? 1300 : 600;
  const i = parse(said, db);
  if (['open', 'call', 'facetime'].includes(i.do)) return i.do === 'open' || i.num ? 550 : 1100;
  if (['time', 'date', 'stop', 'notes', 'undo', 'popNote', 'timerOff', 'help'].includes(i.do)) return 500;
  return 1300;
}
function hush() { const r = rec; rec = null; if (r) try { r.abort(); } catch {} }
function noMic(why) {
  active = false; hush(); rest();
  if (PREVIEW) { show('المايك مش مفتوح هون. لو ظهر طلب السماح، بعد الموافقة بترجع الصفحة تفتح والمايك بيشتغل. المايك بيشتغل من سفاري، مش من تطبيق Claude.'); return; }
  if (noMic.quiet) { noMic.quiet = false; return; }
  show(why === 'not-allowed'
    ? 'المايك مش مسموح لـ ORDO. ممكن السماح من إعدادات الآيفون، أو الحكي من مايك الكيبورد بالخانة تحت.'
    : 'التعرّف على الصوت مش شغال هون. الخانة تحت بتسمع من مايك الكيبورد، والبديل الأسرع هو Siri من صفحة الإعداد.');
  $('text').focus();
}

/* ————— الصوت: رد ————— */
let voice = null, mute = false; // iOS ما بيسمح بالصوت قبل أول لمسة
addEventListener('pointerdown', () => { mute = false; }, true);
const pickVoice = () => { const v = speechSynthesis.getVoices().filter(x => /^ar/i.test(x.lang)); voice = v.find(x => /SA/.test(x.lang)) || v[0] || null; };
if ('speechSynthesis' in window) { pickVoice(); speechSynthesis.addEventListener?.('voiceschanged', pickVoice); }

function speak(text) {
  return new Promise(done => {
    if (mute || !db.set.speak || !('speechSynthesis' in window)) return done();
    hush(); speechSynthesis.cancel(); speaking = true; face('talk-on', '');
    const u = new SpeechSynthesisUtterance(text);
    u.lang = 'ar-SA'; u.rate = 1.15; if (voice) u.voice = voice;
    let over = false;
    const end = () => { if (over) return; over = true; speaking = false; rest(); done(); };
    u.onend = u.onerror = end;
    // iOS أحياناً ما بيبلّغ إنه خلّص الحكي
    setTimeout(() => { if (!over) { speechSynthesis.cancel(); end(); } }, 2500 + text.length * 110);
    speechSynthesis.speak(u);
  });
}

function heard(t, live) { $('heard').hidden = !t; $('heard').textContent = t; $('heard').className = live ? 'live' : ''; }
function show(t, ...buttons) { $('reply').textContent = t; $('act').replaceChildren(...buttons); }
async function say(t, ...buttons) { show(t, ...buttons); await speak(t); }

/* ————— التنفيذ ————— */
const btn = (label, fn, cls = '') => el('button', { type: 'button', className: 'btn ' + cls, textContent: label, onclick: fn });

async function ask(intent, need, q, ...buttons) {
  pending = { intent, need };
  await say(q, ...buttons);
  if (pending?.intent === intent) { active = active || db.set.loop; listen(); }
}
const addApp = name => { if (!db.apps.some(a => norm(a) === norm(name))) db.apps.push(name); save(); };
async function tell(t) { await say(t); again(); }
function again() { if (db.set.loop && active) listen(); else { active = false; rest(); } }

async function launch(i, t) {
  if (PREVIEW) {
    const w = webUrl(i, db.set);
    if (!w) return tell('هاد الأمر بيشتغل بس لما ORDO ينزل على جوالك، مش بنسخة التجربة.');
    const label = { call: `اتصال: ${i.num}`, facetime: `فيس تايم: ${i.num}`, msg: 'فتح الرسالة' }[i.do] || 'فتح';
    await say(i.do === 'call' ? `رقم ${i.who || i.num} جاهز.` : i.do === 'msg' ? 'الرسالة جاهزة.' : t, el('a', { className: 'btn', href: w, target: '_blank', rel: 'noopener', textContent: label }));
    face('done', 'جاهز');
    return setTimeout(() => { if ($('mic').classList.contains('done')) rest(); again(); }, 2500);
  }
  const link = url(i, db.set);
  hush(); // التنفيذ أول، بدون انتظار الصوت
  show(t, el('a', { className: 'btn', href: link, textContent: 'لو ما فتح، من هون' }));
  if (i.do === 'open' && !link.startsWith('shortcuts:')) $('act').append(btn('ربطه باختصار', () => go({ do: 'unknownApp', name: i.app }), 'line'));
  face('done', 'تمّ');
  setTimeout(() => { if ($('mic').classList.contains('done')) rest(); again(); }, 2500);
  location.href = link;
}

async function handle(said, fromLink) {
  heard(said);
  if (pending) {
    const { intent: i, need } = pending; pending = null;
    if (isNo(said)) return tell('تمام، لغيتها.');
    if (need === 'confirm') { if (isYes(said)) return go(i, true); }
    else if (need === 'who') {
      const p = parse('اتصل ب' + said, db);
      return go({ ...i, who: p.who, num: p.num, many: p.many });
    } else if (need === 'num') {
      const n = digits(said);
      if (!n) return ask(i, 'num', 'ما سمعت رقم. شو الرقم؟');
      if (i.who && !findContact(i.who, db.contacts)) { db.contacts.push({ name: i.who, num: n }); save(); }
      return go({ ...i, num: n });
    } else if (need === 'cc') {
      const n = said && digits(said.replace(/\+/g, '')) || norm(said).replace(/\D/g, '');
      if (!n) return ask(i, 'cc', 'ما سمعت رقم. شو مفتاح الدولة؟');
      db.set.cc = n.replace(/^00/, ''); save();
      return go(i);
    } else if (need === 'text') return go({ ...i, text: said });
    else if (need === 'q') return go({ ...i, q: said });
  }
  return go(parse(said, db), false, fromLink);
}

async function go(i, ok, fromLink) {
  const sure = ok || (db.set.direct && !fromLink);
  const yn = [btn('نعم', () => { hush(); speechSynthesis?.cancel(); pending = null; go(i, true); }, 'gray'), btn('لا', () => { hush(); pending = null; tell('تمام، لغيتها.'); }, 'line')];
  // أمر وصل من رابط: أي تعديل على البيانات أو تشغيل اختصار بده تأكيد
  if (fromLink && !ok && ['define', 'addContact', 'popNote', 'shortcut', 'undo', 'timerOff'].includes(i.do)) return ask(i, 'confirm', 'وصلني أمر من رابط. أنفّذه؟', ...yn);

  switch (i.do) {
    case 'none': return again();
    case 'stop': active = false; pending = null; hush(); await say('تمام، سكّرت المايك.'); active = false; return rest();
    case 'call': case 'facetime': case 'msg': {
      if (!i.who && !i.num) return ask(i, 'who', i.do === 'msg' ? 'لمين أبعت؟' : 'بمين أتصل؟');
      if (i.many) return ask({ ...i, many: undefined }, 'who', `عندي ${i.many.join('، و')}. مين فيهم؟`);
      if (!i.num) return ask(i, 'num', `ما عندي رقم ${i.who}. شو الرقم؟`);
      if (i.do === 'msg') {
        if (!i.text) return ask(i, 'text', `شو أكتب لـ ${i.who || i.num}؟`);
        const auto = autoSms(i, db.set);
        if (!auto && i.via === 'wa' && !intl(i.num, db.set.cc)) return ask(i, 'cc', 'لواتساب بدي مفتاح الدولة. شو هو؟');
        if (!sure) return ask(i, 'confirm', `لـ ${i.who || i.num}: "${i.text}". أجهّزها؟`, ...yn);
        if (auto) return launch(i, `ببعت لـ ${i.who || i.num}`);
        return launch(i, i.via === 'wa' ? 'الرسالة جاهزة بواتساب، ضايل كبسة الإرسال.' : 'الرسالة جاهزة، ضايل كبسة الإرسال.');
      }
      if (!sure) return ask(i, 'confirm', `أتصل بـ ${i.who || i.num}؟`, ...yn);
      return launch(i, `بتصل بـ ${i.who || i.num}`);
    }
    case 'go': return i.q ? launch(i, `الطريق على ${i.q}`) : ask(i, 'q', 'لوين؟');
    case 'near': return launch(i, `بدوّر على أقرب ${i.q}`);
    case 'play': return i.q ? launch(i, `${i.q} على ${i.on === 'spotify' ? 'سبوتيفاي' : 'يوتيوب'}`) : ask(i, 'q', 'شو أشغّل؟');
    case 'search': return i.q ? launch(i, `ببحث عن ${i.q}`) : ask(i, 'q', 'عن شو أبحث؟');
    case 'open': return launch(i, `بفتح ${i.app}`);
    case 'shortcut': return launch(i, `بشغّل ${i.name}`);
    case 'note':
      if (!i.text) return ask(i, 'text', 'شو أسجّل؟');
      db.notes.unshift({ t: i.text, at: Date.now() }); save();
      return tell(i.remind ? 'سجّلتها بالملاحظات. تنبيه بوقت محدد بده اختصار من صفحة الإعداد.' : 'سجّلتها.');
    case 'notes': return tell(db.notes.length ? db.notes.slice(0, 10).map(n => n.t).join('.\n') : 'ما في ملاحظات.');
    case 'popNote': { if (db.notes.length) undo = [...db.notes]; const n = db.notes.shift(); save(); return tell(n ? `مسحت: ${n.t}` : 'ما في ملاحظات.'); }
    case 'clearNotes':
      if (!db.notes.length) return tell('ما في ملاحظات.');
      if (!sure) return ask(i, 'confirm', `أمسح كل الملاحظات؟ عددها ${db.notes.length}.`, ...yn);
      undo = db.notes; db.notes = []; save(); return tell('مسحتها كلها. كلمة "تراجع" بترجّعها.');
    case 'undo': { if (!undo) return tell('ما في شي أرجّعه.'); db.notes = undo; undo = null; save(); return tell('رجّعت الملاحظات.'); }
    case 'addContact': {
      const c = findContact(i.who, db.contacts);
      if (c && norm(c.name) === norm(i.who)) c.num = i.num; else db.contacts.push({ name: i.who, num: i.num });
      save(); return tell(`حفظت رقم ${i.who}.`);
    }
    case 'define': db.custom = db.custom.filter(c => norm(c.phrase) !== norm(i.phrase)); db.custom.push({ phrase: i.phrase, shortcut: i.shortcut }); save();
      return tell(`لما أسمع "${i.phrase}" بشغّل اختصار ${i.shortcut}.`);
    case 'needShortcut':
      if (PREVIEW) return tell(`${i.phrase} بيشتغل بس لما ORDO ينزل على جوالك، مش بنسخة التجربة.`);
      $('cPhrase').value = i.phrase; $('cName').value = i.phrase;
      return say(`${i.phrase} بده اختصار من تطبيق الاختصارات، مرة وحدة بس.`, btn('تجهيز الأمر', () => { view('setup'); $('cPhrase').scrollIntoView({ block: 'center' }); })).then(again);
    case 'timer':
      if (!i.sec) return tell('ما فهمت المدة. مثلاً: مؤقت خمس دقايق.');
      db.timer = Date.now() + i.sec * 1000; save(); return tell('المؤقت بلّش.');
    case 'timerOff': { const had = db.timer; db.timer = 0; save(); return tell(had ? 'لغيت المؤقت.' : 'ما في مؤقت شغال.'); }
    case 'time': return tell('الساعة ' + new Date().toLocaleTimeString('ar-u-nu-latn', { hour: 'numeric', minute: '2-digit' }));
    case 'date': return tell(new Date().toLocaleDateString('ar-u-nu-latn', { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' }));
    case 'calc': return tell(String(i.value));
    case 'help': return tell('بتصل، بجهّز رسالة واتساب، بفتح تطبيقات، بشغّل يوتيوب، بدلّك على الطريق، بسجّل ملاحظات، وبحسب. وبشغّل أي اختصار بكلمة منك.');
    case 'unknownApp':
      if (PREVIEW) return tell(`${i.name} بينفتح بس لما ORDO ينزل على جوالك، مش بنسخة التجربة.`);
      if (ok) { addApp(i.name); return launch({ do: 'open', app: i.name, url: shortcutUrl(i.name) }, `بفتح ${i.name}`); }
      return ask(i, 'confirm', `لأول مرة، ${i.name} بده اختصار بنفس الاسم وفيه "فتح التطبيق". الاختصار جاهز؟`, ...yn);
    default: return tell('ما فهمت عليك. ممكن تعيدها بطريقة تانية؟');
  }
}

/* ————— المؤقت ————— */
let audio = null;
function unlock() { try { audio ||= new (window.AudioContext || window.webkitAudioContext)(); audio.resume?.(); } catch {} }
function ring() {
  if (!audio) return;
  for (let k = 0; k < 6; k++) {
    const o = audio.createOscillator(), g = audio.createGain(), t = audio.currentTime + k * .45;
    o.frequency.value = k % 2 ? 660 : 880; g.gain.setValueAtTime(.25, t); g.gain.exponentialRampToValueAtTime(.001, t + .4);
    o.connect(g).connect(audio.destination); o.start(t); o.stop(t + .42);
  }
}
function tick() {
  $('clock').hidden = !db.timer;
  if (!db.timer) return;
  const s = Math.ceil((db.timer - Date.now()) / 1000);
  if (s <= 0) { db.timer = 0; save(); $('clock').hidden = true; ring(); show('خلص المؤقت.'); return; }
  const p = n => String(n).padStart(2, '0');
  $('clock').textContent = (s >= 3600 ? Math.floor(s / 3600) + ':' : '') + p(Math.floor(s / 60) % 60) + ':' + p(s % 60);
}
setInterval(tick, 500);
$('clock').onclick = () => go({ do: 'timerOff' });

/* ————— الصفحات ————— */
function view(id) {
  document.querySelectorAll('main>section').forEach(s => { s.hidden = s.id !== id; });
  document.querySelectorAll('nav button').forEach(b => (b.dataset.go === id ? b.setAttribute('aria-current', 'page') : b.removeAttribute('aria-current')));
}
document.querySelector('.face').onclick = () => view('setup');
document.querySelector('nav').onclick = e => { const b = e.target.closest('[data-go]'); if (b) view(b.dataset.go); };

function rows(id, items, main, sub, drop, empty) {
  $(id).replaceChildren(...(items.length ? items.map((x, k) => el('li', {},
    el('div', {}, main(x), el('small', {}, el('bdi', { textContent: sub(x) }))),
    el('button', { type: 'button', textContent: 'حذف', onclick: () => { drop.splice(k, 1); save(); } }))) : [el('li', { className: 'none', textContent: empty })]));
}
function draw() {
  rows('noteList', db.notes, n => n.t, n => new Date(n.at).toLocaleString('ar-u-nu-latn', { day: 'numeric', month: 'long', hour: 'numeric', minute: '2-digit' }), db.notes, 'لسا ما في ملاحظات.');
  rows('peopleList', db.contacts, c => c.name, c => c.num, db.contacts, 'لسا ما في أسماء. أول اتصال باسم جديد بيسأل عن رقمه وبيحفظه.');
  rows('cmdList', db.custom, c => c.phrase, c => 'اختصار: ' + c.shortcut, db.custom, 'لسا ما في أوامر خاصة.');
  rows('appList', db.apps, a => a, () => 'اختصار بنفس الاسم', db.apps, 'لسا ما في تطبيقات مضافة. المشهورة مثل واتساب ويوتيوب جاهزة بدون إضافة.');
  $('sAuto').checked = db.set.auto; $('sLoop').checked = db.set.loop; $('sSpeak').checked = db.set.speak; $('sCall').checked = db.set.callShortcut;
  $('sDirect').checked = db.set.direct; $('sMsg').checked = db.set.msgShortcut;
  $('siriUrl').textContent = new URL(`app.html?k=${db.key}&q=`, location.href).href;
  if (document.activeElement !== $('sCc')) $('sCc').value = db.set.cc;
}
const bind = (id, k) => { $(id).onchange = e => { db.set[k] = e.target.checked; save(); }; };
bind('sAuto', 'auto'); bind('sLoop', 'loop'); bind('sSpeak', 'speak'); bind('sCall', 'callShortcut'); bind('sMsg', 'msgShortcut'); bind('sDirect', 'direct');
$('sCc').oninput = e => { db.set.cc = digits(e.target.value) || e.target.value.replace(/\D/g, ''); save(); };

$('addPerson').onsubmit = e => {
  e.preventDefault();
  const num = digits($('pNum').value), name = $('pName').value.trim();
  if (!num || !name) return $('pNum').focus();
  db.contacts.push({ name, num }); save(); e.target.reset();
};
$('addApp').onsubmit = e => { e.preventDefault(); const n = $('aName').value.trim(); if (n) addApp(n); e.target.reset(); };
$('addCmd').onsubmit = e => {
  e.preventDefault();
  const phrase = $('cPhrase').value.trim(), shortcut = $('cName').value.trim();
  if (!phrase || !shortcut) return;
  db.custom = db.custom.filter(c => norm(c.phrase) !== norm(phrase)); db.custom.push({ phrase, shortcut }); save(); e.target.reset();
};
async function copy(text, b) {
  const was = b.textContent;
  try { await navigator.clipboard.writeText(text); b.textContent = 'انتسخ'; } catch { b.textContent = 'ما انتسخ'; }
  setTimeout(() => { b.textContent = was; }, 1600);
}
document.querySelector('[data-copy]').onclick = e => copy($('siriUrl').textContent, e.currentTarget);
$('export').onclick = e => copy(JSON.stringify({ contacts: db.contacts, notes: db.notes, custom: db.custom, apps: db.apps, cc: db.set.cc, key: db.key }), e.currentTarget);
$('import').onclick = () => {
  try {
    const d = JSON.parse($('importText').value);
    const str = (a, ...k) => (Array.isArray(a) ? a.filter(x => x && k.every(p => typeof x[p] === 'string')) : []);
    const add = (list, more, key) => { const have = new Set(list.map(key)); more.forEach(x => { if (!have.has(key(x))) { have.add(key(x)); list.push(x); } }); };
    add(db.contacts, str(d.contacts, 'name', 'num').map(c => ({ name: c.name, num: digits(c.num) })).filter(c => c.num), c => norm(c.name) + c.num);
    add(db.notes, str(d.notes, 't').map(n => ({ t: n.t, at: +n.at || Date.now() })), n => n.t + n.at);
    add(db.custom, str(d.custom, 'phrase', 'shortcut').map(c => ({ phrase: c.phrase, shortcut: c.shortcut })), c => norm(c.phrase));
    if (Array.isArray(d.apps)) d.apps.filter(a => typeof a === 'string' && a.trim()).forEach(addApp);
    if (typeof d.key === 'string' && /^\w{8,40}$/.test(d.key)) db.key = d.key;
    if (!db.set.cc && /^\d{1,4}$/.test(d.cc)) db.set.cc = d.cc;
    save(); $('importText').value = ''; $('setupMsg').textContent = 'وصلت البيانات.';
  } catch { $('setupMsg').textContent = 'النص الملصوق مش بيانات ORDO.'; }
};

/* ————— البداية ————— */
$('mic').onclick = () => {
  unlock();
  if (speaking) { speechSynthesis.cancel(); return; }
  if (rec) { active = false; hush(); return rest(); }
  active = true; silent = broken = 0; listen();
};
$('typed').onsubmit = e => {
  e.preventDefault(); unlock();
  const t = $('text').value.trim(); if (!t) return;
  $('text').value = ''; $('text').blur(); hush(); window.speechSynthesis?.cancel(); handle(t);
};
let resume = false;
document.addEventListener('visibilitychange', () => {
  if (document.hidden) { resume = active; hush(); rest(); }
  else if (resume && active) { silent = 0; listen(); }
});

save(); tick();
const params = new URLSearchParams(location.search), q = params.get('q');
if (q !== null) history.replaceState(null, '', location.pathname);
if (q?.trim()) {
  mute = true;
  // بعد ما تخلص الصفحة تحميل، وإلا فتح التطبيق بيقطعها بالنص
  const start = () => setTimeout(() => handle(q.trim().slice(0, 500), params.get('k') !== db.key), 50);
  document.readyState === 'complete' ? start() : addEventListener('load', start, { once: true });
}
else if (db.set.auto && SR && matchMedia('(display-mode: standalone)').matches) { noMic.quiet = true; active = true; listen(); }

if (PREVIEW) {
  const hot = window.claude?.hot;
  hot?.snapshot?.(() => ({ text: $('text').value }));
  hot?.ready?.(d => { if (d?.text) $('text').value = d.text; });
} else if ('serviceWorker' in navigator) navigator.serviceWorker.register('sw.js').catch(() => {});
