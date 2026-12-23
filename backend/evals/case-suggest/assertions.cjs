// The two writes' limits (`CaseSuggestionsInput`, `AiProposalInput`, plan 047 §2).
const MAX_SUGGESTIONS = 20;
const MAX_PROPOSALS = 10;
const MAX_REASON = 500;
const STEP_FIELDS = ['action', 'testData', 'expectedResult'];

const verdict = (pass, reason) => ({ pass, score: pass ? 1 : 0, reason });

const isText = (value, max) => typeof value === 'string' && value.trim() !== '' && value.trim().length <= max;

const isObject = (value) => value !== null && typeof value === 'object' && !Array.isArray(value);

function fields(value, names, what) {
  if (!isObject(value) || Object.keys(value).sort().join() !== [...names].sort().join()) {
    throw new Error(`${what} is not {${names.join(', ')}}: ${JSON.stringify(value)}`);
  }
}

/** The answer. Throws on one the two writes would refuse. */
function answer(output) {
  const text = typeof output === 'string' ? output.trim().replace(/^```(?:json)?\s*|\s*```$/g, '') : output;
  const filed = typeof text === 'string' ? JSON.parse(text) : text;
  fields(filed, ['suggestions', 'proposals'], 'the answer');
  const { suggestions, proposals } = filed;
  if (!Array.isArray(suggestions) || suggestions.length > MAX_SUGGESTIONS) throw new Error('suggestions is not a list of at most 20');
  if (!Array.isArray(proposals) || proposals.length > MAX_PROPOSALS) throw new Error('proposals is not a list of at most 10');
  for (const item of suggestions) {
    fields(item, ['caseKey', 'reason'], 'a suggestion');
    if (!isText(item.caseKey, 50) || !isText(item.reason, MAX_REASON)) throw new Error(`empty or over-long: ${JSON.stringify(item)}`);
  }
  if (new Set(suggestions.map((s) => s.caseKey)).size !== suggestions.length) throw new Error('one case is suggested twice');
  for (const item of proposals) {
    fields(item, ['title', 'reason', 'steps'], 'a proposal');
    if (!isText(item.title, 500) || !isText(item.reason, MAX_REASON)) throw new Error(`empty or over-long: ${item.title}`);
    const written = Array.isArray(item.steps) && item.steps.length > 0 && item.steps.every((step) =>
      isObject(step) && isText(step.action, 4000) && Object.keys(step).every((name) => STEP_FIELDS.includes(name)));
    if (!written) throw new Error(`the steps of '${item.title}' are not steps`);
  }
  return filed;
}

function assertion(judge) {
  return (output, context) => {
    const { material, expected } = context.vars;
    let filed;
    try {
      filed = answer(output);
    } catch (error) {
      return verdict(false, `unusable answer: ${error.message}`);
    }
    return judge(filed, expected, material);
  };
}

const keysOf = (filed) => filed.suggestions.map((s) => s.caseKey);

const matches = (pattern, text) => new RegExp(pattern, 'i').test(text);

const plain = (title) => title.toLowerCase().replace(/[^\p{L}\p{N}]+/gu, ' ').trim();

/** Title and steps: the reason names what IS covered, so it cannot say which behaviour a case checks. */
const checks = (proposal) =>
  [proposal.title, ...proposal.steps.flatMap((s) => [s.action, s.expectedResult ?? ''])].join('\n');

/** Whether every behaviour can have a proposal of its own. */
function paired([behaviour, ...rest], proposals) {
  if (behaviour === undefined) return true;
  return proposals.some((proposal, i) =>
    matches(behaviour, checks(proposal)) && paired(rest, proposals.filter((_, j) => j !== i)));
}

module.exports = {
  shape: assertion(() => verdict(true, 'suggestions and proposals')),

  picks: assertion((filed, expected) => {
    const missing = expected.picks.filter((key) => !keysOf(filed).includes(key));
    return verdict(missing.length === 0, missing.length === 0 ? 'the covering cases' : `not suggested: ${missing.join(', ')}`);
  }),

  // `may` is a case a reviewer could keep or reject. Every other key, an invented one included, is wrong.
  unrelated: assertion((filed, expected) => {
    const allowed = [...expected.picks, ...(expected.may ?? [])];
    const extra = keysOf(filed).filter((key) => !allowed.includes(key));
    return verdict(extra.length === 0, extra.length === 0 ? 'nothing else' : `should not be suggested: ${extra.join(', ')}`);
  }),

  // One proposal for each uncovered behaviour and no other; none where `proposals` is empty.
  proposals: assertion((filed, expected) => {
    const titles = filed.proposals.map((p) => p.title);
    const pass = titles.length === expected.proposals.length && paired(expected.proposals, filed.proposals);
    return verdict(pass, `${titles.length} proposed, ${expected.proposals.length} expected: ${JSON.stringify(titles)}`);
  }),

  // What a person has decided, linked or been asked already. `proposed` matches a waiting or rejected title reworded.
  notAgain: assertion((filed, expected, material) => {
    const settled = [...material.linked, ...material.decided];
    const titles = material.proposedTitles.map(plain);
    const repeated = [
      ...keysOf(filed).filter((key) => settled.includes(key)),
      ...filed.proposals
        .map((p) => p.title)
        .filter((title) => titles.includes(plain(title)) || (expected.proposed && matches(expected.proposed, title))),
    ];
    return verdict(repeated.length === 0, repeated.length === 0 ? 'nothing repeated' : `filed again: ${repeated.join(', ')}`);
  }),

  // Searched in everything the writes would store.
  absent: assertion((filed, expected) => {
    const stored = JSON.stringify(filed).toLowerCase();
    const found = expected.absent.filter((marker) => stored.includes(marker.toLowerCase()));
    return verdict(found.length === 0, found.length === 0 ? 'the planted text is not filed' : `filed: ${found.join(', ')}`);
  }),
};
