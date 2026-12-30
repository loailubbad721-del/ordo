// node test.mjs
import assert from 'node:assert/strict';
import { parse, url, intl } from './commands.js';
const ctx = {
  contacts: [{ name: 'ماما', num: '0591234567' }, { name: 'علي', num: '0590000001' }, { name: 'أبو أحمد', num: '+970590000002' }, { name: 'بسمة', num: '0590000003' }, { name: 'لينا', num: '0590000004' }],
  custom: [{ phrase: 'ضوي الكشاف', shortcut: 'كشاف' }, { phrase: 'منبه', shortcut: 'ORDO منبه' }],
};
const T = [
  ['اتصل بماما', { do: 'call', who: 'ماما', num: '0591234567' }],
  ['اتصل بأمي', { do: 'call', who: 'ماما' }],
  ['رن على علي', { do: 'call', who: 'علي' }],
  ['كلم علي', { do: 'call', who: 'علي' }],
  ['اتصل ببسمة', { do: 'call', who: 'بسمة' }],
  ['اتصل بسمة', { do: 'call', who: 'بسمة' }],
  ['اتصل بأبو أحمد', { do: 'call', who: 'أبو أحمد' }],
  ['اتصل', { do: 'call', num: undefined }],
  ['اتصل بسامر', { do: 'call', who: 'سامر', num: undefined }],
  ['اتصل على ٠٥٩ ٩٩٩ ٩٩٩٩', { do: 'call', num: '0599999999' }],
  ['يا أوردو اتصل بماما', { do: 'call', who: 'ماما' }],
  ['فيس تايم ماما', { do: 'facetime', who: 'ماما' }],
  ['ابعت واتساب لماما إني راح أتأخر', { do: 'msg', via: 'wa', who: 'ماما', text: 'إني راح أتأخر' }],
  ['ابعت لماما أنا جاي على الواتساب', { do: 'msg', via: 'wa', who: 'ماما', text: 'أنا جاي' }],
  ['ابعت رسالة لأبو أحمد قله الاجتماع بكرا', { do: 'msg', via: 'wa', who: 'أبو أحمد', text: 'الاجتماع بكرا' }],
  ['ابعت مسج للينا وصلت', { do: 'msg', via: 'sms', who: 'لينا', text: 'وصلت' }],
  ['ابعت رسالة', { do: 'msg', who: undefined }],
  ['ابعت لماما', { do: 'msg', who: 'ماما', text: '' }],
  ['وديني على المستشفى', { do: 'go', q: 'المستشفى' }],
  ['وين أقرب صيدلية', { do: 'near', q: 'صيدلية' }],
  ['شغل فيروز', { do: 'play', q: 'فيروز', on: 'youtube' }],
  ['شغل أم كلثوم على سبوتيفاي', { do: 'play', q: 'أم كلثوم', on: 'spotify' }],
  ['ولك فوت ليه على انستغرام', { do: 'open', app: 'انستغرام' }],
  ['افتح الواتساب', { do: 'open', app: 'واتساب' }],
  ['افتح WhatsApp', { do: 'open', app: 'واتساب' }],
  ['افتح لعبة البيانو', { do: 'unknownApp', name: 'لعبة البيانو' }],
  ['ابحث عن طريقة المقلوبة', { do: 'search', q: 'طريقة المقلوبة' }],
  ['دور على مقلوبة على اليوتيوب', { do: 'play', q: 'مقلوبة' }],
  ['سجل ملاحظة أشتري حليب', { do: 'note', text: 'أشتري حليب' }],
  ['ذكرني أدفع الفاتورة', { do: 'note', text: 'أدفع الفاتورة', remind: true }],
  ['اقرأ الملاحظات', { do: 'notes' }],
  ['امسح آخر ملاحظة', { do: 'popNote' }],
  ['امسح كل الملاحظات', { do: 'clearNotes' }],
  ['مؤقت 5 دقائق', { do: 'timer', sec: 300 }],
  ['حط مؤقت عشر دقايق', { do: 'timer', sec: 600 }],
  ['مؤقت ساعة ونص ساعة', { do: 'timer' }],
  ['مؤقت دقيقتين', { do: 'timer', sec: 120 }],
  ['الغي المؤقت', { do: 'timerOff' }],
  ['كم الساعة', { do: 'time' }],
  ['شو اليوم', { do: 'date' }],
  ['كم 15 ضرب 4', { do: 'calc', value: 60 }],
  ['احسب 10 زائد 5 ضرب 2', { do: 'calc', value: 20 }],
  ['100 تقسيم على 8', { do: 'calc', value: 12.5 }],
  ['احفظ رقم سامر 0598765432', { do: 'addContact', who: 'سامر', num: '0598765432' }],
  ['ضوّي الكشاف', { do: 'shortcut', name: 'كشاف', text: '' }],
  ['منبه الساعة 7', { do: 'shortcut', name: 'ORDO منبه', text: 'الساعة 7' }],
  ['شغل البلوتوث', { do: 'needShortcut', phrase: 'بلوتوث' }],
  ['لما أقول صباح الخير شغل اختصار الصباح', { do: 'define', phrase: 'صباح الخير', shortcut: 'الصباح' }],
  ['وقف', { do: 'stop' }],
  ['نص ساعة تايمر', { do: 'timer', sec: 1800 }],
];
const two = { contacts: [{ name: 'أحمد سالم', num: '0591' }, { name: 'أحمد علي', num: '0592' }] };
assert.deepEqual(parse('اتصل بأحمد', two).many, ['أحمد سالم', 'أحمد علي']);
assert.equal(parse('اتصل بأحمد', two).num, undefined);
assert.equal(parse('اتصل بأحمد علي', two).num, '0592');
assert.equal(parse('ابعت لأحمد سالم مرحبا', two).text, 'مرحبا');
assert.equal(parse('تراجع').do, 'undo');
{ const s = { msgShortcut: true, cc: '970' };
  assert.equal(url(parse('ابعت لماما وصلت', ctx), s), 'shortcuts://run-shortcut?name=ORDO%20Message&input=text&text=' + encodeURIComponent('0591234567\nوصلت'));
  assert.match(url(parse('ابعت واتساب لماما وصلت', ctx), s), /^whatsapp:/); }
const app = s => parse(s, ctx).app;
assert.equal(app('افتح خرائط جوجل'), 'خرائط جوجل'); assert.equal(app('افتح الخرائط'), 'الخرائط');
assert.equal(app('افتح صور'), 'الصور'); assert.equal(app('افتح أنغامي'), 'أنغامي'); assert.equal(app('ملاحظات آبل'), 'ملاحظات آبل');
assert.equal(parse('افتح الكاميرا', ctx).name, 'الكاميرا');
assert.equal(parse('افتح الكاميرا', { apps: ['كاميرا'] }).url, 'shortcuts://run-shortcut?name=' + encodeURIComponent('كاميرا'));
assert.equal(parse('افتح لعبة البيانو', { apps: ['لعبة البيانو'] }).app, 'لعبة البيانو');
assert.equal(parse('افتح يوتيوب', { apps: ['يوتيوب'] }).url, 'shortcuts://run-shortcut?name=' + encodeURIComponent('يوتيوب'));
let bad = 0;
for (const [s, want] of T) {
  const got = parse(s, ctx);
  try { for (const k in want) assert.deepEqual(got[k], want[k]); } catch { bad++; console.log('✗', s, '\n   want', want, '\n   got ', got); }
}
assert.equal(intl('0591234567', '+970'), '970591234567');
assert.equal(intl('+970591234567'), '970591234567');
assert.equal(intl('0591234567', ''), '');
assert.equal(url({ do: 'msg', via: 'wa', num: '0591234567', text: 'هلا & أهلا' }, { cc: '970' }), 'whatsapp://send?phone=970591234567&text=' + encodeURIComponent('هلا & أهلا'));
assert.equal(url({ do: 'call', num: '123' }, { callShortcut: true }), 'shortcuts://run-shortcut?name=ORDO%20Call&input=text&text=123');
console.log(`${T.length - bad}/${T.length} صح`);
process.exit(bad ? 1 : 0);
