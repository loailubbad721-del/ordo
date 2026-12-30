// حوار ORDO للتطبيق: كلام المستخدم داخل، ونتيجة وحدة طالعة: { say, url, effect, ask, stop }
// منطق صرف بدون واجهة، فبينفحص بـ node ios/dialog.test.mjs
import { parse, url, intl, digits, norm, clean, seconds, matches, isYes, isNo, shortcutUrl } from '../commands.js';

const S = { contacts: [], saved: [], notes: [], apps: [], custom: [], cc: '' };
let pending = null, undo = null;

const people = () => [...S.saved, ...S.contacts];
const ctx = () => ({ contacts: people(), apps: S.apps, custom: S.custom });
const ask = (i, need, say) => { pending = { i, need }; return { say, ask: need }; };
const tell = say => ({ say });

// "الساعة 7 ونص المسا" ← أقرب وقت جاي بهالساعة
export function clock(n, now = new Date()) {
  const m = n.match(/(?:ال)?ساعه (\d{1,2})(?::(\d{2}))?( ونص| وربع| الا ربع| وثلث)?(?: (ال)?(صبح|صباحا|فجر|ظهر|عصر|مغرب|مسا|مساء|ليل|بالليل))?/);
  if (!m || +m[1] > 24) return null;
  let h = +m[1] % 24, min = +(m[2] || 0);
  if (m[3] === ' ونص') min = 30; else if (m[3] === ' وربع') min = 15; else if (m[3] === ' وثلث') min = 20; else if (m[3] === ' الا ربع') { h = (h + 23) % 24; min = 45; }
  const part = m[5];
  const at = hour => { const d = new Date(now); d.setHours(hour, min, 0, 0); if (d <= now) d.setDate(d.getDate() + 1); if (/بكرا|بكره|غدا/.test(n) && d.toDateString() === now.toDateString()) d.setDate(d.getDate() + 1); return d; };
  if (/صبح|صباحا|فجر/.test(part || '')) return at(h % 12);
  if (part) return at(h < 12 ? (part.includes('ليل') && h < 5 ? h : h + 12) : h);
  if (h > 12 || h === 0) return at(h);
  return new Date(Math.min(at(h % 12), at(h % 12 + 12)));
}

export function init(json) { Object.assign(S, JSON.parse(json)); }
export const snapshot = () => JSON.stringify({ saved: S.saved, notes: S.notes, apps: S.apps, custom: S.custom, cc: S.cc });
export const waiting = () => (pending ? pending.need : '');
export function cancel() { pending = null; }
export function removeNote(k) { undo = [...S.notes]; S.notes.splice(k, 1); }

// كم ملّي ثانية سكوت بتكفي قبل التنفيذ
export function patience(said) {
  if (pending) return ['text', 'q', 'num'].includes(pending.need) ? 1300 : 550;
  const n = norm(said), i = parse(said, ctx());
  if (/كشاف|سطوع/.test(n)) return 500;
  if (i.do === 'open' || (['call', 'facetime'].includes(i.do) && i.num)) return 500;
  if (['time', 'date', 'stop', 'notes', 'undo', 'popNote', 'timerOff', 'help'].includes(i.do)) return 450;
  return 1200;
}

export const step = said => JSON.stringify(turn(said));

function turn(said) {
  if (pending) {
    const { i, need } = pending; pending = null;
    if (isNo(said)) return tell('تمام، لغيتها.');
    if (need === 'confirm') { if (isYes(said)) return go(i, true); }
    else if (need === 'who') { const p = parse('اتصل ب' + said, ctx()); return go({ ...i, who: p.who, num: p.num, many: p.many }); }
    else if (need === 'num') {
      const n = digits(said);
      if (!n) return ask(i, 'num', 'ما سمعت رقم. شو الرقم؟');
      if (i.who && !matches(i.who, people()).length) S.saved.push({ name: i.who, num: n });
      return go({ ...i, num: n });
    } else if (need === 'cc') {
      const n = clean(said).replace(/\D/g, '').replace(/^00/, '');
      if (!n) return ask(i, 'cc', 'ما سمعت رقم. شو مفتاح الدولة؟');
      S.cc = n; return go(i);
    } else if (need === 'text') return go({ ...i, text: said });
    else if (need === 'q') return go({ ...i, q: said });
  }
  const o = clean(said), n = norm(said);
  if (/كشاف|فلاش/.test(n) && !S.custom.some(c => n.startsWith(norm(c.phrase)))) {
    const on = !/طف|سكر|اطف/.test(n);
    return { say: on ? 'ضوّيته.' : 'طفيته.', effect: { type: 'torch', on } };
  }
  if (/سطوع|اضاءه الشاشه/.test(n)) {
    const p = n.match(/\d+/);
    return { say: 'تمام.', effect: p ? { type: 'light', to: Math.min(100, +p[0]) / 100 } : { type: 'light', by: /وطي|نزل|خفف|قلل|اخفض/.test(n) ? -0.25 : 0.25 } };
  }
  if (/^(صحيني|فيقني|ذكرني|فكرني|منبه|حط منبه|اضبط منبه|نبهني)/.test(n)) {
    const sec = /بعد/.test(n) ? seconds(n) : 0, at = sec ? new Date(Date.now() + sec * 1000) : clock(n);
    if (at) {
      const what = strip(o) || 'تنبيه من ORDO';
      return { say: `بنبّهك ${sec ? 'بعد ' + span(sec) : at.toLocaleTimeString('ar-u-nu-latn', { hour: 'numeric', minute: '2-digit' })}.`, effect: { type: 'remind', at: at.getTime(), text: what } };
    }
    if (/صحيني|فيقني|منبه|نبهني/.test(n)) return tell('أي ساعة؟ مثلاً: صحيني الساعة 7 الصبح.');
  }
  return go(parse(said, ctx()));
}

const strip = o => o.replace(/^(صحيني|فيقني|ذكرني|فكرني|منبه|نبهني|حط منبه|اضبط منبه)\s*/, '')
  .replace(/بعد\s+(?:(?:\S+\s+)?(?:ساعات|ساعة|ساعه|دقيقة|دقيقه|دقايق|دقائق|ثانية|ثواني)|ساعتين|دقيقتين|نص ساعة|ربع ساعة|ثلث ساعة)/, '')
  .replace(/(?:على\s+)?(?:ال)?ساع[ةه]\s+\d{1,2}(?::\d{2})?(\s+(ونص|وربع|وثلث|إلا ربع|الا ربع))?(\s+(ال)?(صبح|صباحا|فجر|ظهر|عصر|مغرب|مسا|مساء|ليل|بالليل))?/, '')
  .replace(/(^|\s)(بكرا|بكره|إني|اني|انه|إنه)(?=\s|$)/g, ' ').replace(/\s+/g, ' ').trim();
const span = s => (s >= 3600 && s % 3600 === 0 ? `${s / 3600} ساعة` : s % 60 === 0 ? `${s / 60} دقيقة` : `${s} ثانية`);

function go(i, ok) {
  const out = (say, more) => ({ say, url: url(i, S), ...more });
  switch (i.do) {
    case 'none': return {};
    case 'stop': return { say: 'تمام، ارتاح.', stop: true };
    case 'call': case 'facetime': case 'msg': {
      if (i.many) return ask({ ...i, many: undefined }, 'who', `عندي ${i.many.slice(0, 4).join('، و')}. مين فيهم؟`);
      if (!i.who && !i.num) return ask(i, 'who', i.do === 'msg' ? 'لمين؟' : 'بمين أتصل؟');
      if (!i.num) return ask(i, 'num', `ما لقيت ${i.who}. شو الرقم؟`);
      if (i.do !== 'msg') return out(`بتصل بـ ${i.who || i.num}`);
      if (!i.text) return ask(i, 'text', 'شو أكتب؟');
      if (i.via === 'wa' && !intl(i.num, S.cc)) return ask(i, 'cc', 'شو مفتاح الدولة؟');
      return out('الرسالة جاهزة.');
    }
    case 'go': return i.q ? out(`الطريق على ${i.q}`) : ask(i, 'q', 'لوين؟');
    case 'near': return out(`أقرب ${i.q}`);
    case 'play': return i.q ? out(i.q) : ask(i, 'q', 'شو أشغّل؟');
    case 'search': return i.q ? out(`ببحث عن ${i.q}`) : ask(i, 'q', 'عن شو؟');
    case 'open': return out(`بفتح ${i.app}`);
    case 'shortcut': return out(`بشغّل ${i.name}`);
    case 'note': if (!i.text) return ask(i, 'text', 'شو أسجّل؟'); S.notes.unshift({ t: i.text, at: Date.now() }); return tell('سجّلتها.');
    case 'notes': return tell(S.notes.length ? S.notes.slice(0, 10).map(n => n.t).join('.\n') : 'ما في ملاحظات.');
    case 'popNote': { if (!S.notes.length) return tell('ما في ملاحظات.'); undo = [...S.notes]; return tell('مسحت: ' + S.notes.shift().t); }
    case 'clearNotes': if (!S.notes.length) return tell('ما في ملاحظات.'); undo = S.notes; S.notes = []; return tell('مسحتها كلها.');
    case 'undo': if (!undo) return tell('ما في شي أرجّعه.'); S.notes = undo; undo = null; return tell('رجّعتها.');
    case 'addContact': S.saved = S.saved.filter(c => norm(c.name) !== norm(i.who)); S.saved.push({ name: i.who, num: i.num }); return tell(`حفظت ${i.who}.`);
    case 'define': S.custom = S.custom.filter(c => norm(c.phrase) !== norm(i.phrase)); S.custom.push({ phrase: i.phrase, shortcut: i.shortcut }); return tell('حفظت الأمر.');
    case 'timer': return i.sec ? { say: `${span(i.sec)}، بلّش.`, effect: { type: 'timer', sec: i.sec } } : tell('كم دقيقة؟ مثلاً: مؤقت خمس دقايق.');
    case 'timerOff': return { say: 'لغيته.', effect: { type: 'timerOff' } };
    case 'time': return tell(new Date().toLocaleTimeString('ar-u-nu-latn', { hour: 'numeric', minute: '2-digit' }));
    case 'date': return tell(new Date().toLocaleDateString('ar-u-nu-latn', { weekday: 'long', day: 'numeric', month: 'long' }));
    case 'calc': return tell(String(i.value));
    case 'help': return tell('بفتح تطبيقات، بتصل، بجهّز رسائل، بدلّك على الطريق، بشغّل يوتيوب، بنبّهك، بسجّل ملاحظات، وبضوّي الكشاف.');
    case 'needShortcut': return tell(`آبل ما بتسمح لأي تطبيق يغيّر ${i.phrase}.`);
    case 'unknownApp':
      if (ok) { S.apps.push(i.name); return { say: `بفتح ${i.name}`, url: shortcutUrl(i.name) }; }
      return ask(i, 'confirm', `${i.name} بده اختصار بنفس الاسم أول مرة. جاهز؟`);
    default: return tell('ما فهمت، احكيها بطريقة تانية.');
  }
}
