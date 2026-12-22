const FIELDS = ['key', 'revision', 'area', 'audience', 'stack', 'summary'];
const MAX_SUMMARY = 200;

const verdict = (pass, reason) => ({ pass, score: pass ? 1 : 0, reason });
const same = (a, b) => a.trim().toLowerCase() === b.trim().toLowerCase();

/** The one answer for the case's issue. Throws on a payload `tcms_write_sorting` would refuse. */
function answer(output, issue) {
  const text = typeof output === 'string' ? output.trim().replace(/^```(?:json)?\s*|\s*```$/g, '') : output;
  const payload = typeof text === 'string' ? JSON.parse(text) : text;
  const results = payload?.results;
  if (!Array.isArray(results) || results.length !== 1) throw new Error('expected {"results": [one answer]}');
  const [result] = results;
  if (result?.key !== issue.key) throw new Error(`answered key ${result?.key}, not ${issue.key}`);
  for (const [name, value] of Object.entries(result)) {
    if (!FIELDS.includes(name)) throw new Error(`'${name}' is not a field of an answer`);
    if (value !== null && typeof value !== 'string') throw new Error(`'${name}' is not a string`);
  }
  if (result.revision != null && result.revision !== issue.revision) throw new Error('the revision was changed');
  return result;
}

function check(judge) {
  return (output, context) => {
    const { batch, expected } = context.vars;
    const [issue] = batch.issues;
    let result;
    try {
      result = answer(output, issue);
    } catch (error) {
      return verdict(false, `unusable answer: ${error.message}`);
    }
    return judge(result, expected, batch, issue);
  };
}

/** A name from the lists, `null` for "leave it out", or `{new: [words]}` for a proposal the lists do not hold. */
function named(field, got, want, known = []) {
  const said = `${field}: ${JSON.stringify(got ?? null)}, expected ${JSON.stringify(want)}`;
  if (want === null) return verdict(got == null, said);
  if (got == null) return verdict(false, said);
  if (typeof want === 'string') return verdict(same(got, want), said);
  const isNew = !known.some((name) => same(name, got));
  // A word starts the match, so "ci" does not accept "Pricing".
  const onTopic = want.new.some((word) => new RegExp(`\\b${word}`, 'i').test(got));
  return verdict(isNew && got.length <= 100 && onTopic, said);
}

module.exports = {
  area: check((result, expected, batch) =>
    named('area', result.area, expected.area, [...batch.areas, ...batch.proposedAreas])),
  audience: check((result, expected) => named('audience', result.audience, expected.audience)),
  stack: check((result, expected) => named('stack', result.stack, expected.stack)),
  summary: check((result, expected, batch, issue) => {
    const { summary } = result;
    // An issue whose audience cannot be told has too little text to require a summary.
    if (summary == null) return verdict(expected.audience === null, 'no summary');
    const keyPrefix = issue.key.split('-')[0];
    const problems = [
      summary.trim() === '' && 'empty',
      /[\r\n]/.test(summary) && 'more than one line',
      summary.length > MAX_SUMMARY && `${summary.length} characters`,
      new RegExp(`\\b${keyPrefix}-\\d+`, 'i').test(summary) && 'holds an issue key',
    ].filter(Boolean);
    return verdict(problems.length === 0, problems.join(', ') || 'one plain line');
  }),
};
