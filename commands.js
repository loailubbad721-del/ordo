// فهم الأوامر العربية وتحويلها لروابط. بدون DOM، عشان ينفحص لحاله.

const MAP = { 'أ': 'ا', 'إ': 'ا', 'آ': 'ا', 'ٱ': 'ا', 'ة': 'ه', 'ى': 'ي', 'ؤ': 'و', 'ئ': 'ي' };

// تنظيف النص مع الحفاظ على كلام المستخدم
export const clean = s => String(s)
  .replace(/[\u064B-\u065F\u0670\u0640\u200e\u200f]/g, '')
  .replace(/[٠-٩]/g, d => '٠١٢٣٤٥٦٧٨٩'.indexOf(d))
  .replace(/[؟?!،,؛;:.]+(?=\s|$)/g, '')
  .replace(/\s+/g, ' ').trim();

// توحيد الحروف حرف بحرف: نفس الطول ونفس عدد الكلمات
export const norm = s => clean(s).replace(/[أإآٱةىؤئ]/g, c => MAP[c]).toLowerCase();

export const APPS = [
  ['واتساب', 'whatsapp://', /^(ال)?(واتس\S*|وتس\S*|whats\S*)/],
  ['انستغرام', 'instagram://app', /^(ال)?(انست\S*|insta\S*)/],
  ['يوتيوب', 'youtube://', /^(ال)?(يوتيوب|يوتوب|youtube)/],
  ['تيك توك', 'snssdk1233://', /^(ال)?(تيك ?توك|tik ?tok)/],
  ['سناب شات', 'snapchat://', /^(ال)?(سناب\S*|snap\S*)/],
  ['فيسبوك', 'fb://', /^(ال)?(فيس ?بوك|فيس$|facebook)/],
  ['ماسنجر', 'fb-messenger://', /^(ال)?(ماسنجر|مسنجر|messenger)/],
  ['تلغرام', 'tg://', /^(ال)?(تل[يه]?[غجق]رام|telegram)/],
  ['إكس', 'twitter://', /^(ال)?(تويتر|اكس|twitter|x$)/],
  ['سبوتيفاي', 'spotify://', /^(ال)?(سبوتيفاي|spotify)/],
  ['نتفلكس', 'nflx://', /^(ال)?(نتفل\S*|netflix)/],
  ['الخرائط', 'maps://', /^(ال)?(خرايط|خريطه|ماب\S*|maps)/],
  ['الموسيقى', 'music://', /^(ال)?(موسيقي|ميوزك|music)/],
  ['الرسائل', 'sms:', /^(ال)?(رسايل|مسجات|messages)/],
  ['البريد', 'message://', /^(ال)?(بريد|ايميل\S*|mail)/],
  ['جيميل', 'googlegmail://', /^(ال)?(جيميل|gmail)/],
  ['التقويم', 'calshow://', /^(ال)?(تقويم|رزنامه|calendar)/],
  ['الصور', 'photos-redirect://', /^(ال)?(صور|استوديو|photos)/],
  ['الاختصارات', 'shortcuts://', /^(ال)?(اختصارات|shortcuts)/],
  ['كروم', 'googlechrome://', /^(ال)?(كروم|chrome)/],
  ['كلود', 'claude://', /^(ال)?(كلود|claude)/],
  ['ثريدز', 'barcelona://', /^(ال)?(ثريدز|threads)/],
  ['بنترست', 'pinterest://', /^(ال)?(بنترست|بينترست|pinterest)/],
  ['لينكدإن', 'linkedin://', /^(ال)?(لينكد\S*|linkedin)/],
  ['ريديت', 'reddit://', /^(ال)?(ريديت|reddit)/],
  ['ديسكورد', 'discord://', /^(ال)?(ديسكورد|دسكورد|discord)/],
  ['تويتش', 'twitch://', /^(ال)?(تويتش|twitch)/],
  ['زووم', 'zoomus://', /^(ال)?(زوم|زووم|zoom)/],
  ['تيمز', 'msteams://', /^(ال)?(تيمز|teams)/],
  ['أوتلوك', 'ms-outlook://', /^(ال)?(اوتلوك|outlook)/],
  ['سيغنال', 'sgnl://', /^(ال)?(سيغنال|سيجنال|signal)/],
  ['فايبر', 'viber://', /^(ال)?(فايبر|viber)/],
  ['خرائط جوجل', 'comgooglemaps://', /^(جوجل ماب\S*|خرايط (جوجل|غوغل)|google maps)/],
  ['ويز', 'waze://', /^(ال)?(ويز|waze)/],
  ['أوبر', 'uber://', /^(ال)?(اوبر|uber)/],
  ['كريم', 'careem://', /^(ال)?(كريم|careem)$/],
  ['جوجل درايف', 'googledrive://', /^(جوجل درايف|درايف|google drive)/],
  ['صور جوجل', 'googlephotos://', /^(جوجل فوتو\S*|google photos)/],
  ['ترجمة جوجل', 'googletranslate://', /^(ال)?(ترجمه|google translate)/],
  ['شات جي بي تي', 'chatgpt://', /^(ال)?(شات ?جي ?بي ?تي|chat ?gpt)/],
  ['شازام', 'shazam://', /^(ال)?(شازام|shazam)/],
  ['ساوند كلاود', 'soundcloud://', /^(ال)?(ساوند ?كلاود|soundcloud)/],
  ['أنغامي', 'anghami://', /^(ال)?(انغامي|anghami)/],
  ['باي بال', 'paypal://', /^(ال)?(باي ?بال|paypal)/],
  ['كانفا', 'canva://', /^(ال)?(كانفا|canva)/],
  ['كاب كات', 'capcut://', /^(ال)?(كاب ?كات|capcut)/],
  ['نوشن', 'notion://', /^(ال)?(نوشن|notion)/],
  ['دولينجو', 'duolingo://', /^(ال)?(دولينجو|دوولينجو|duolingo)/],
  ['آب ستور', 'itms-apps://', /^(ال)?(اب ?ستور|متجر\S*|app store)/],
  ['البودكاست', 'podcasts://', /^(ال)?(بودكاست|podcasts?)/],
  ['الكتب', 'ibooks://', /^(ال)?كتب$/],
  ['الصحة', 'x-apple-health://', /^(ال)?صحه$/],
  ['المحفظة', 'shoebox://', /^(ال)?محفظه$/],
  ['الملفات', 'shareddocuments://', /^(ال)?(ملفات|files)$/],
  ['التذكيرات', 'x-apple-reminderkit://', /^(ال)?تذكيرات$/],
  ['ملاحظات آبل', 'mobilenotes://', /^ملاحظات (ابل|الايفون|الجوال)/],
  ['مذكرات الصوت', 'voicememos://', /^(ال)?(مذكرات (ال)?صوتيه|مسجل|تسجيلات)/],
  ['الطقس', 'weather://', /^(ال)?(طقس|weather)$/],
  ['سفاري', 'x-web-search://', /^(ال)?(سفاري|safari)$/],
];
// خرائط جوجل قبل خرائط آبل، والأدق قبل الأعم
export const findApp = n => APPS.filter(a => a[2].test(n)).sort((a, b) => n.match(b[2])[0].length - n.match(a[2])[0].length)[0];
const same = (a, b) => norm(a).replace(/^ال/, '') === norm(b).replace(/^ال/, '');

const KIN = [['ماما', 'امي', 'الوالده'], ['بابا', 'ابي', 'ابوي', 'الوالد'], ['اخوي', 'اخي'], ['اختي', 'خيتي']];

// كل الأسماء المحتملة: التطابق الكامل بيغلب، وبعده بداية الاسم
export function matches(said, contacts) {
  const n = norm(said);
  if (!n) return [];
  const forms = new Set([n, n.replace(/^لل/, 'ال'), n.replace(/^ل/, ''), n.replace(/^ب/, ''), n.replace(/^ع(?=ال)/, '')]);
  for (const f of [...forms]) {
    forms.add(f.replace(/^ال/, ''));
    KIN.filter(k => k.includes(f)).flat().forEach(k => forms.add(k));
  }
  forms.delete('');
  const list = contacts.map(c => [c, norm(c.name)]);
  const full = list.find(([, c]) => forms.has(c) || forms.has(c.replace(/^ال/, '')));
  if (full) return [full[0]];
  return list.filter(([, c]) => [...forms].some(f => f.length > 2 && c.startsWith(f + ' '))).map(x => x[0]);
}
export const findContact = (said, contacts) => { const m = matches(said, contacts); return m.length === 1 ? m[0] : null; };

export const digits = s => {
  const m = clean(s).replace(/[\s()-]/g, '').match(/\+?\d{3,}/);
  return m ? m[0] : '';
};

const WORDS = { واحد: 1, واحده: 1, ثنتين: 2, تنتين: 2, اثنين: 2, ثلاث: 3, تلات: 3, ثلاثه: 3, تلاته: 3, اربع: 4, اربعه: 4, خمس: 5, خمسه: 5,
  ست: 6, سته: 6, سبع: 7, سبعه: 7, ثمان: 8, تمن: 8, ثمانيه: 8, تمانيه: 8, تسع: 9, تسعه: 9, عشر: 10, عشره: 10, خمستعشر: 15, عشرين: 20,
  ثلاثين: 30, تلاتين: 30, اربعين: 40, خمسين: 50, ستين: 60 };
const num = w => (/^\d+(\.\d+)?$/.test(w) ? +w : WORDS[w]);

export function seconds(n) {
  if (/نص(ف)? ساعه/.test(n)) return 1800;
  if (/ربع ساعه/.test(n)) return 900;
  if (/ثلث ساعه|تلت ساعه/.test(n)) return 1200;
  let t = 0;
  const w = n.split(' ');
  w.forEach((x, i) => {
    x = x.replace(/^و(?=[دسث])/, '');
    const unit = /^(ساعه|ساعات)$/.test(x) ? 3600 : /^(دقيقه|دقايق)$/.test(x) ? 60 : /^(ثانيه|ثواني)$/.test(x) ? 1 : 0;
    if (unit) t += unit * (num((w[i - 1] || '').replace(/^و/, '')) ?? num(w[i - 1]) ?? 1);
    if (x === 'ساعتين') t += 7200;
    if (x === 'دقيقتين') t += 120;
    if (x === 'ثانيتين') t += 2;
  });
  return t;
}

export function calc(n) {
  const s = n.replace(/^(كم|احسب|احسبلي|قديش|شو|يساوي)\s+/, '').replace(/\s*(يساوي|كم|=)\s*(كم)?$/, '');
  const ops = { '+': '+', 'زايد': '+', 'و': '+', '-': '-', '−': '-', 'ناقص': '-', '*': '*', '×': '*', 'x': '*', 'ضرب': '*', 'في': '*', '/': '/', '÷': '/', 'تقسيم': '/', 'علي': '/', 'قسمه': '/' };
  const t = s.replace(/(\d)\s*([+*×÷/−x-])\s*(?=\d)/g, '$1 $2 ').split(' ').filter(Boolean);
  const out = [];
  for (const w of t) {
    const v = num(w);
    if (v !== undefined) { if (typeof out.at(-1) === 'number') return null; out.push(v); }
    else if (ops[w]) { if (typeof out.at(-1) === 'number') out.push(ops[w]); else if (ops[w] !== '/') return null; }
    else return null;
  }
  if (out.length < 3 || out.length % 2 === 0) return null;
  for (let i = 1; i < out.length;) {
    if (out[i] === '*' || out[i] === '/') out.splice(i - 1, 3, out[i] === '*' ? out[i - 1] * out[i + 1] : out[i - 1] / out[i + 1]);
    else i += 2;
  }
  let r = out[0];
  for (let i = 1; i < out.length; i += 2) r = out[i] === '+' ? r + out[i + 1] : r - out[i + 1];
  return Number.isFinite(r) ? +r.toFixed(6) : null;
}

const YES = /^(نعم|اه|اها|ايوه|ايوا|اي|اكيد|نفذ|تمام|اوكي|اوك|ok|yes|ماشي|يلا|صح|ابعت|اتصل)$/;
const NO = /^(لا|لا لا|الغي|الغاء|بطلت|كنسل|خلص لا|لا شكرا)$/;
export const isYes = s => YES.test(norm(s));
export const isNo = s => NO.test(norm(s));

const FILL = /^(?:(?:يا|هاي|هي)\s+)?(?:اوردو|أوردو|ordo)\s+|^(?:ولك|طيب|لو سمحت|من فضلك|ممكن|رجاء|بدي ياك|بدي اياك|بدي)\s+/;
const DEVICE = [['كشاف', /كشاف|فلاش/], ['منبه', /منبه/], ['واي فاي', /واي ?فاي|wifi|wi-fi/], ['بلوتوث', /بلوتوث/], ['سطوع', /سطوع|اضاءه الشاشه/],
  ['صامت', /صامت|عدم الازعاج/], ['لقطة شاشة', /سكرين|لقطه شاشه/]];

export function parse(text, ctx = {}) {
  const contacts = ctx.contacts || [], custom = ctx.custom || [];
  let o = clean(text), n = norm(o);
  for (let m; (m = n.match(FILL));) { o = o.slice(m[0].length); n = n.slice(m[0].length); }
  if (!n) return { do: 'none' };
  // re.exec مع إرجاع المجموعة من كلام المستخدم الأصلي
  const hit = re => {
    const m = n.match(new RegExp(re.source, 'd'));
    return m && m.map((x, i) => (m.indices[i] ? o.slice(...m.indices[i]).trim() : ''));
  };
  let m;

  if (/^(وقف|وقفي|اسكت|بس|خلص|توقف|سكر|وقف (ال)?استماع|باي|مع السلامه)$/.test(n)) return { do: 'stop' };

  if ((m = hit(/^لما (?:اقول|احكي|اقلك|احكيلك) (.+?) (?:شغل|نفذ) (?:(?:ال)?اختصار )?(.+)$/))) return { do: 'define', phrase: m[1], shortcut: m[2] };

  const c = custom.filter(x => { const p = norm(x.phrase); return p && (n === p || n.startsWith(p + ' ')); })
    .sort((a, b) => b.phrase.length - a.phrase.length)[0];
  if (c) return { do: 'shortcut', name: c.shortcut, text: o.split(' ').slice(norm(c.phrase).split(' ').length).join(' ') };

  if (/(كم|قديش|شو) (صارت )?(ال)?ساعه|^الساعه كم/.test(n)) return { do: 'time' };
  if (/^(شو|ايش|اي) (ال)?(يوم|تاريخ)|تاريخ اليوم/.test(n)) return { do: 'date' };
  if (/^(مساعده|ساعدني|شو (بتعرف|بتقدر)|الاوامر)/.test(n)) return { do: 'help' };

  if (/^(الغي|وقف|سكر) (ال)?(موقت|تايمر)/.test(n)) return { do: 'timerOff' };
  if (/موقت|تايمر/.test(n)) return { do: 'timer', sec: seconds(n) };

  const r = calc(n);
  if (r !== null) return { do: 'calc', value: r };

  if ((m = hit(/^(?:ضيف|ضيفي|اضف|احفظ|احفظي|سجل) (?:(?:رقم|اسم) )?(.+?)(?: رقمه\S*)? (\+?\d[\d\s-]{5,})$/))) return { do: 'addContact', who: m[1], num: digits(m[2]) };

  if (/^(اقرا|اقرالي|اعرض|شو|افتح)\S* (في )?(ال)?(ملاحظات|دفتر)\S*/.test(n)) return { do: 'notes' };
  if (/^(تراجع|رجع|رجعها|رجعهم|رجعيها|رجعلي ياها)$/.test(n)) return { do: 'undo' };
  if (/^(امسح|احذف|شيل) (كل )(ال)?ملاحظات/.test(n)) return { do: 'clearNotes' };
  if (/^(امسح|احذف|شيل) (اخر )?(ال)?ملاحظه/.test(n)) return { do: 'popNote' };

  if ((m = hit(/^(?:فيس ?تايم|facetime)(?: (?:مع|علي)(?= ))?(?: (.+))?$/))) return who('facetime', m[1]);
  if ((m = hit(/^(?:اتصلي|اتصل|اتصال|رن|رني|دق|دقي|كلم|كلمي|خابر|احكي مع)(?: (?:علي|مع)(?= ))?(?: (.+))?$/))) return who('call', m[1]);

  if (/^(ابعت|ابعتي|ابعث|ابعثي|ارسل|ارسلي|راسل|بعت|اكتب رساله|اكتب ل|رساله|واتس\S* )/.test(n)) return message();

  if ((m = hit(/^(?:وديني|خدني|خذني|كيف (?:بروح|اروح|اوصل|بوصل)|الطريق|اتجاهات)(?: (?:علي|الي|ع|ل)(?= ))?(?: (.+))?$/))) return { do: 'go', q: m[1] };
  if ((m = hit(/^(?:وين )?((?:اقرب) .+)$/))) return { do: 'near', q: m[1].replace(/^\S+ /, '') };

  if ((m = hit(/^(?:سجل|سجلي|سجللي|اكتب|اكتبلي|اكتبي|دون|ملاحظه|ذكرني|فكرني)(?: (?:عندك|ملاحظه|انه|انو))*(?: (.+))?$/)))
    return { do: 'note', text: m[1], remind: /^(ذكرني|فكرني)/.test(n) };

  const open = n.match(/^(?:افتح|افتحي|افتحلي|فتح|فوت|فوتي|ادخل|روح|شغل|شغلي)(?: (?:لي|ليه))?(?: (?:علي|الي|ع)(?= ))?(?: (?:تطبيق|برنامج))? (.+)$/);
  // تطبيقات المستخدم (اختصار باسم التطبيق) إلها الأولوية
  const said = open ? o.slice(-open[1].length) : o;
  const mine = (ctx.apps || []).find(a => same(a, said));
  if (mine) return { do: 'open', app: mine, url: shortcutUrl(mine) };
  if (open) { const a = findApp(open[1]); if (a && open[1].split(' ').length <= 2) return { do: 'open', app: a[0], url: a[1] }; }

  const d = DEVICE.find(x => x[1].test(n));
  if (d) return { do: 'needShortcut', phrase: d[0] };

  if ((m = hit(/^(?:شغل|شغلي|شغللي|سمعني|حط|حطلي) (.+?)(?: (?:علي|من|في|ع) (?:ال)?(يوتيوب|سبوتيفاي|spotify|youtube))?$/)))
    return { do: 'play', q: m[1], on: /سبوت|spot/i.test(m[2]) ? 'spotify' : 'youtube' };
  if ((m = hit(/^(?:ابحث|ابحثي|ابحثلي|دور|دورلي|دوري|فتش|جوجل)(?: (?:علي|في) (?:ال)?(?:جوجل|غوغل))?(?: (?:عن|علي)(?= ))?(?: (.+?))?(?: (?:علي|في|ب) (?:ال)?(يوتيوب|youtube|جوجل|غوغل))?$/)))
    return /يوت|you/i.test(m[2]) ? { do: 'play', q: m[1], on: 'youtube' } : { do: 'search', q: m[1] };

  if (open) return { do: 'unknownApp', name: o.slice(-open[1].length) };
  const bare = findApp(n);
  if (bare && n.split(' ').length <= 2) return { do: 'open', app: bare[0], url: bare[1] };
  return { do: 'unknown', text: o };

  function who(kind, said) { return { do: kind, ...person(said) }; }
  function person(said) {
    if (!said) return {};
    const m = matches(said, contacts);
    if (m.length === 1) return { who: m[0].name, num: m[0].num };
    if (m.length) return { who: said, many: m.map(c => c.name) };
    const d = digits(said);
    return d ? { who: d, num: d } : { who: said.replace(/^ب(?=.{3})|^ل(?=.{3})/, '') };
  }
  function message() {
    let ow = o.split(' '), nw = n.split(' '), via = 'wa', named = false;
    const cut = (i, k = 1) => { ow.splice(i, k); nw.splice(i, k); };
    if (!/^واتس|^رساله/.test(nw[0])) cut(0);
    const channel = i => {
      if (/^(ب|ع|عال|بال|ال|وال)?واتس/.test(nw[i] || '')) { via = 'wa'; named = true; }
      else if (/^(ب|ال)?(sms|مسج|نصيه)$/.test(nw[i] || '')) { via = 'sms'; named = true; }
      else return false;
      cut(i);
      if (/^(علي|ع|في|ب)$/.test(nw[i - 1] || '')) cut(i - 1);
      return true;
    };
    if (nw.length > 2) channel(nw.length - 1);
    for (let i = 0; i < 3;) {
      if (/^(رساله|رسايل)$/.test(nw[i] || '')) cut(i);
      else if (i < 3 && channel(i)) i = 0;
      else i++;
    }
    while (/^(علي|ل|الي|ع)$/.test(nw[0] || '') && nw.length > 1) cut(0);
    if (!nw.length) return { do: 'msg', via, named };
    const mark = nw.findIndex((w, i) => i > 0 && /^(انه|انو|اني|قله|قوله|قلها|قوليله|وقله|وقلها|واكتب|اكتب|واكتبله|فيها|نصها|احكيله|احكيلها)$/.test(w));
    if (mark > 0) {
      const keep = nw[mark] === 'اني' ? mark : mark + 1;
      return { do: 'msg', via, named, ...person(ow.slice(0, mark).join(' ')), text: ow.slice(keep).join(' ') };
    }
    const lead = nw.findIndex(w => !/^\+?\d+$/.test(w));
    if (lead > 0) return { do: 'msg', via, named, ...person(ow.slice(0, lead).join('')), text: ow.slice(lead).join(' ') };
    for (let k = Math.min(4, nw.length); k > 0; k--) {
      const c = findContact(ow.slice(0, k).join(' '), contacts);
      if (c && norm(c.name).split(' ').length >= k) return { do: 'msg', via, named, who: c.name, num: c.num, text: ow.slice(k).join(' ') };
    }
    return { do: 'msg', via, named, ...person(ow[0]), text: ow.slice(1).join(' ') };
  }
}

const e = encodeURIComponent;
export const shortcutUrl = (name, text) => `shortcuts://run-shortcut?name=${e(name)}${text ? `&input=text&text=${e(text)}` : ''}`;

// رقم دولي بدون + لواتساب. بيرجع '' لو ناقص مفتاح الدولة
export function intl(number, cc) {
  if (number.startsWith('+')) return number.slice(1);
  if (number.startsWith('00')) return number.slice(2);
  const code = String(cc || '').replace(/\D/g, '');
  if (code && number.startsWith(code)) return number;
  return code ? code + number.replace(/^0/, '') : '';
}

// رسالة بتنبعت لحالها عن طريق اختصار، إلا لو واتساب انذكر بالاسم
export const autoSms = (i, set) => !!set.msgShortcut && (i.via === 'sms' || !i.named);

export function url(i, set = {}) {
  switch (i.do) {
    case 'call': return set.callShortcut ? shortcutUrl('ORDO Call', i.num) : `tel:${i.num}`;
    case 'facetime': return `facetime:${i.num}`;
    case 'msg': if (autoSms(i, set)) return shortcutUrl('ORDO Message', `${i.num}\n${i.text}`);
      return i.via === 'sms' ? `sms:${i.num}&body=${e(i.text)}` : `whatsapp://send?phone=${intl(i.num, set.cc)}&text=${e(i.text)}`;
    case 'go': return `maps://?daddr=${e(i.q)}`;
    case 'near': return `maps://?q=${e(i.q)}`;
    case 'play': return i.on === 'spotify' ? `spotify:search:${e(i.q)}` : `youtube://www.youtube.com/results?search_query=${e(i.q)}`;
    case 'search': return `https://www.google.com/search?q=${e(i.q)}`;
    case 'open': return i.url;
    case 'shortcut': return shortcutUrl(i.name, i.text);
  }
  return '';
}

// روابط ويب عادية لنسخة التجربة، لأنها ما بتقدر تفتح روابط التطبيقات. '' يعني ما في بديل
const WEB = { 'واتساب': 'wa.me', 'انستغرام': 'www.instagram.com', 'يوتيوب': 'www.youtube.com', 'تيك توك': 'www.tiktok.com', 'سناب شات': 'www.snapchat.com', 'فيسبوك': 'www.facebook.com',
  'ماسنجر': 'www.messenger.com', 'تلغرام': 'web.telegram.org', 'إكس': 'x.com', 'سبوتيفاي': 'open.spotify.com', 'نتفلكس': 'www.netflix.com', 'الخرائط': 'maps.apple.com', 'الموسيقى': 'music.apple.com',
  'جيميل': 'mail.google.com', 'كلود': 'claude.ai', 'ثريدز': 'www.threads.com', 'بنترست': 'www.pinterest.com', 'لينكدإن': 'www.linkedin.com', 'ريديت': 'www.reddit.com', 'ديسكورد': 'discord.com',
  'خرائط جوجل': 'maps.google.com', 'جوجل درايف': 'drive.google.com', 'صور جوجل': 'photos.google.com', 'ترجمة جوجل': 'translate.google.com', 'شات جي بي تي': 'chatgpt.com', 'أنغامي': 'play.anghami.com', 'كانفا': 'www.canva.com' };
export function webUrl(i, set = {}) {
  switch (i.do) {
    case 'call': return `tel:${i.num}`;
    case 'facetime': return `facetime:${i.num}`;
    case 'msg': return i.via === 'sms' ? `sms:${i.num}&body=${e(i.text)}` : `https://wa.me/${intl(i.num, set.cc)}?text=${e(i.text)}`;
    case 'go': return `https://maps.apple.com/?daddr=${e(i.q)}`;
    case 'near': return `https://maps.apple.com/?q=${e(i.q)}`;
    case 'play': return i.on === 'spotify' ? `https://open.spotify.com/search/${e(i.q)}` : `https://www.youtube.com/results?search_query=${e(i.q)}`;
    case 'search': return url(i);
    case 'open': return WEB[i.app] && !i.url.startsWith('shortcuts:') ? `https://${WEB[i.app]}/` : '';
  }
  return '';
}
