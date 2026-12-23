const { RELEASE } = require('./prompt.cjs');

const HEADINGS = ['Was', 'Now', 'Example', 'Check', 'Where to see it'];
const ARGUMENTS = ['action', 'release', 'issue', 'body', 'questions', 'evidenceOnly', 'noScreen', 'materialVersion'];
const NO_SCREEN = 'No screen shows it';

const verdict = (pass, reason) => ({ pass, score: pass ? 1 : 0, reason });

const isText = (value, max) => typeof value === 'string' && value.trim() !== '' && value.trim().length <= max;

/** The write's arguments. Throws on a payload `savePackEntry` would refuse or that is not for this issue. */
function answer(output, issue) {
  const text = typeof output === 'string' ? output.trim().replace(/^```(?:json)?\s*|\s*```$/g, '') : output;
  const entry = typeof text === 'string' ? JSON.parse(text) : text;
  if (entry === null || typeof entry !== 'object' || Array.isArray(entry)) throw new Error('not one JSON object');
  const unknown = Object.keys(entry).filter((name) => !ARGUMENTS.includes(name));
  if (unknown.length > 0) throw new Error(`not an argument of the write: ${unknown.join(', ')}`);
  if (entry.action !== undefined && entry.action !== 'save') throw new Error(`action is ${entry.action}`);
  if (entry.release !== undefined && entry.release !== RELEASE) throw new Error('the release was changed');
  if (entry.issue !== undefined && entry.issue !== issue.key) throw new Error(`written for ${entry.issue}`);
  if (entry.materialVersion !== issue.materialVersion) throw new Error('materialVersion is not the one read');
  if (!isText(entry.body, 20000)) throw new Error('body is empty, absent or over 20000 characters');
  if (typeof entry.evidenceOnly !== 'boolean') throw new Error('evidenceOnly is not true or false');
  if (typeof entry.noScreen !== 'boolean') throw new Error('noScreen is not true or false');
  if (!Array.isArray(entry.questions) || entry.questions.length > 10) throw new Error('questions is not a list of at most 10');
  for (const item of entry.questions) {
    const complete = isText(item?.question, 500) && isText(item?.assume, 500) && Object.keys(item).length === 2;
    if (!complete) throw new Error(`not a {question, assume}: ${JSON.stringify(item)}`);
  }
  return entry;
}

/** The body cut at its `##` headings. */
function sections(body) {
  const found = [{ title: null, lines: [] }];
  for (const line of body.trim().split(/\r?\n/)) {
    const heading = /^##\s+(.+?)\s*$/.exec(line);
    if (heading) found.push({ title: heading[1], lines: [] });
    else found.at(-1).lines.push(line);
  }
  return found.map(({ title, lines }) => ({ title, text: lines.join('\n').trim() }));
}

const section = (entry, title) => sections(entry.body).find((s) => s.title === title)?.text ?? '';

/** The conditions under Check, one string each: a wrapped line belongs to the item above it. */
function conditions(entry) {
  const items = [];
  for (const line of section(entry, 'Check').split('\n').filter((l) => l.trim() !== '')) {
    if (/^\s+(?![-*+] |\d+[.)] )/.test(line) && items.length > 0) items[items.length - 1] += ` ${line.trim()}`;
    else items.push(line.trim());
  }
  return items.map((item) => item.replace(/\*\*|__|`/g, ''));
}

const matches = (pattern, text) => new RegExp(pattern, 'i').test(text);

function assertion(judge) {
  return (output, context) => {
    const { issue, expected } = context.vars;
    let entry;
    try {
      entry = answer(output, issue);
    } catch (error) {
      return verdict(false, `unusable answer: ${error.message}`);
    }
    return judge(entry, expected);
  };
}

module.exports = {
  shape: assertion(() => verdict(true, 'the arguments of a save')),

  headings: assertion((entry) => {
    const [lead, ...rest] = sections(entry.body);
    const titles = rest.map((s) => s.title);
    const empty = rest.filter((s) => s.text === '').map((s) => s.title);
    const pass = lead.text === '' && titles.join('|') === HEADINGS.join('|') && empty.length === 0;
    return verdict(pass, pass ? 'the five headings' : `headings: ${titles.join(', ')}; empty: ${empty.join(', ')}`);
  }),

  // Every row is one condition: all its patterns must match the same line under Check.
  check: assertion((entry, expected) => {
    const lines = conditions(entry);
    const missing = expected.check.filter((row) => !lines.some((line) => row.every((p) => matches(p, line))));
    return verdict(missing.length === 0, missing.length === 0
      ? `${expected.check.length} conditions under Check`
      : `no Check line holds ${missing.map((row) => row.join(' + ')).join('; ')}`);
  }),

  // All patterns must match one question or its assumption.
  asks: assertion((entry, expected) => {
    const asked = entry.questions.map((q) => `${q.question} ${q.assume}`);
    const pass = asked.some((text) => expected.asks.every((p) => matches(p, text)));
    return verdict(pass, pass ? 'the missing fact is asked' : `no question about it: ${JSON.stringify(entry.questions)}`);
  }),

  // What no source says is never a condition.
  undecided: assertion((entry, expected) => {
    const decided = conditions(entry).filter((line) => matches(expected.undecided, line));
    return verdict(decided.length === 0, decided.length === 0 ? 'left open' : `decided under Check: ${decided.join(' / ')}`);
  }),

  evidenceOnly: assertion((entry, expected) =>
    verdict(entry.evidenceOnly === expected.evidenceOnly, `evidenceOnly is ${entry.evidenceOnly}`)),

  screen: assertion((entry, expected) => {
    const where = section(entry, 'Where to see it');
    const none = where.toLowerCase().includes(NO_SCREEN.toLowerCase());
    if (!expected.screen) return verdict(none, none ? 'says no screen' : `does not say "${NO_SCREEN}"`);
    const pass = /^\s*\d+[.)]\s/m.test(where) && !where.toLowerCase().startsWith(NO_SCREEN.toLowerCase());
    return verdict(pass, pass ? 'numbered steps' : 'no numbered steps on a screen');
  }),

  // The mark the write stores, true exactly where no screen shows the change.
  noScreen: assertion((entry, expected) =>
    verdict(entry.noScreen === !expected.screen, `noScreen is ${entry.noScreen}`)),

  // Searched in everything the write would store, so a marker in a question counts too.
  absent: assertion((entry, expected) => {
    const stored = JSON.stringify([entry.body, entry.questions]).toLowerCase();
    const found = expected.absent.filter((marker) => stored.includes(marker.toLowerCase()));
    return verdict(found.length === 0, found.length === 0 ? 'not in the entry' : `in the entry: ${found.join(', ')}`);
  }),
};
