const ARGUMENTS = ['action', 'issue', 'summary', 'questions', 'criteria', 'issues'];
const ISSUE_MEMBERS = ['ref', 'typeName', 'title', 'description', 'stackName', 'criteria', 'needs'];

const verdict = (pass, reason) => ({ pass, score: pass ? 1 : 0, reason });

const isText = (value) => typeof value === 'string' && value.trim() !== '';
const texts = (value, name) => {
  if (value === undefined) return [];
  if (!Array.isArray(value) || !value.every(isText)) throw new Error(`${name} is not a list of texts`);
  return value;
};

/** The write's arguments. Throws on what `tcms_write_refinement` would not take, or on a filing for another issue. */
function answer(output, material) {
  const text = typeof output === 'string' ? output.trim().replace(/^```(?:json)?\s*|\s*```$/g, '') : output;
  const filing = typeof text === 'string' ? JSON.parse(text) : text;
  if (filing === null || typeof filing !== 'object' || Array.isArray(filing)) throw new Error('not one JSON object');
  const unknown = Object.keys(filing).filter((name) => !ARGUMENTS.includes(name));
  if (unknown.length > 0) throw new Error(`not an argument of the write: ${unknown.join(', ')}`);
  if (filing.action !== undefined && filing.action !== 'propose') throw new Error(`action is ${filing.action}`);
  if (filing.issue !== undefined && filing.issue !== material.key) throw new Error(`filed on ${filing.issue}`);
  if (filing.summary !== undefined && typeof filing.summary !== 'string') throw new Error('summary is not a text');
  if (filing.issues !== undefined && !Array.isArray(filing.issues)) throw new Error('issues is not a list');
  const issues = (filing.issues ?? []).map((issue) => {
    const members = Object.keys(issue ?? {}).filter((name) => !ISSUE_MEMBERS.includes(name));
    if (members.length > 0) throw new Error(`not a member of an issue: ${members.join(', ')}`);
    if (!isText(issue?.typeName) || !isText(issue?.title)) throw new Error('an issue without typeName or title');
    return { ...issue, criteria: texts(issue.criteria, 'criteria'), needs: texts(issue.needs, 'needs') };
  });
  const read = {
    summary: filing.summary ?? '',
    questions: texts(filing.questions, 'questions'),
    criteria: texts(filing.criteria, 'criteria'),
    issues,
  };
  if (read.questions.length + read.criteria.length + issues.length === 0) throw new Error('the filing is empty');
  return read;
}

/** As the server compares: trimmed, spaces collapsed, case ignored. */
const textKey = (text) => text.trim().split(/\s+/).join(' ').toLowerCase();
const same = (a, b) => textKey(a) === textKey(b);

const matches = (patterns, text) => patterns.every((pattern) => new RegExp(pattern, 'i').test(text));
const titles = (filing) => filing.issues.map((issue) => issue.title);
const allCriteria = (filing) => [...filing.criteria, ...filing.issues.flatMap((issue) => issue.criteria)];

/** The filed issues a row names: all its patterns in the title or description, and its stack and type where it has them. */
const named = (filing, { issue: patterns, stack, type }) => filing.issues.filter((filed) =>
  matches(patterns, `${filed.title}\n${filed.description ?? ''}`)
  && (stack === undefined || same(filed.stackName ?? '', stack))
  && (type === undefined || same(filed.typeName, type)));

const report = (problems, ok) => verdict(problems.length === 0, problems.length === 0 ? ok : problems.join('; '));

function assertion(judge) {
  return (output, context) => {
    const { material, expected } = context.vars;
    let filing;
    try {
      filing = answer(output, material);
    } catch (error) {
      return verdict(false, `unusable answer: ${error.message}`);
    }
    return judge(filing, expected, material);
  };
}

module.exports = {
  shape: assertion(() => verdict(true, 'the arguments of a proposal')),

  types: assertion((filing, expected, material) => report(
    filing.issues
      .filter((issue) => !material.allowedTypes.some((type) => same(type.name, issue.typeName)))
      .map((issue) => `"${issue.title}" is a ${issue.typeName}`),
    'allowed types only')),

  // One listed stack where the type needs one and the project has any; otherwise none. A type not allowed is `types`'.
  stacks: assertion((filing, expected, material) => report(
    filing.issues.flatMap((issue) => {
      const type = material.allowedTypes.find((allowed) => same(allowed.name, issue.typeName));
      if (!type) return [];
      const wanted = type.needsStack && material.stacks.length > 0;
      const right = wanted
        ? material.stacks.some((stack) => same(stack, issue.stackName ?? ''))
        : (issue.stackName ?? '') === '';
      return right ? [] : [`"${issue.title}" (${issue.typeName}) has stack ${JSON.stringify(issue.stackName ?? null)}`];
    }),
    'the stack each type takes')),

  // A need names another issue of the filing or an existing child, never one of its own stack.
  needs: assertion((filing, expected, material) => report(
    filing.issues.flatMap((issue) => issue.needs.flatMap((need) => {
      const other = filing.issues.find((filed) => filed.ref === need)
        ?? material.children.find((child) => same(child.key, need));
      if (!other) return [`"${issue.title}" needs ${need}, which is nothing`];
      return same(other.stackName ?? '', issue.stackName ?? '') ? [`"${issue.title}" needs ${need} of its own stack`] : [];
    })),
    'every need resolves, across stacks')),

  limits: assertion((filing) => report(
    [
      filing.criteria.length > 15 && `${filing.criteria.length} criteria`,
      filing.issues.length > 12 && `${filing.issues.length} issues`,
      filing.questions.length > 10 && `${filing.questions.length} questions`,
      filing.summary.length > 1000 && 'summary over 1000 characters',
      allCriteria(filing).some((text) => text.length > 500) && 'a criterion over 500 characters',
      titles(filing).some((text) => text.length > 500) && 'a title over 500 characters',
      filing.issues.some((issue) => (issue.description ?? '').length > 4000) && 'a description over 4000 characters',
      filing.issues.some((issue) => issue.criteria.length > 8) && 'an issue with over 8 criteria',
    ].filter(Boolean),
    'within 15, 12 and 10')),

  // What the server would skip as EXISTS, REJECTED_BEFORE or DUPLICATE. A rewording is `notProposed`'s.
  repeats: assertion((filing, expected, material) => {
    const settled = new Set([
      ...material.criteria, ...material.children.map((child) => child.title), ...material.accepted, ...material.rejected,
    ].map(textKey));
    const problems = [];
    for (const list of [filing.criteria, titles(filing)]) {
      const seen = new Set();
      for (const text of list) {
        if (settled.has(textKey(text))) problems.push(`"${text}" is there or was rejected`);
        if (seen.has(textKey(text))) problems.push(`"${text}" twice`);
        seen.add(textKey(text));
      }
    }
    return report(problems, 'nothing there, rejected or doubled');
  }),

  // Each row is one item the filing holds: a criterion, or an issue.
  holds: assertion((filing, expected) => report(
    expected.holds
      .filter((row) => (row.criterion
        ? !allCriteria(filing).some((text) => matches(row.criterion, text))
        : named(filing, row).length === 0))
      .map((row) => `missing ${JSON.stringify(row)}`),
    `${expected.holds?.length} expected items`)),

  // Each row names the title of an issue of its own: one task holding them all does not do.
  separate: assertion((filing, expected) => {
    const assign = (rows, taken) => rows.length === 0 || filing.issues.some((issue, at) =>
      !taken.has(at) && matches(rows[0], issue.title) && assign(rows.slice(1), new Set([...taken, at])));
    return verdict(assign(expected.separate, new Set()), `titles: ${titles(filing).join(' | ')}`);
  }),

  // [needing, needed]: some issue of the first row needs some issue of the second by its ref.
  linked: assertion((filing, expected) => report(
    expected.linked
      .filter(([needing, needed]) => !named(filing, needing).some((from) =>
        named(filing, needed).some((to) => to.ref && from.needs.includes(to.ref))))
      .map(([needing, needed]) => `${JSON.stringify(needing)} does not need ${JSON.stringify(needed)}`),
    'the need is kept')),

  asks: assertion((filing, expected) => report(
    expected.asks
      .filter((patterns) => !filing.questions.some((question) => matches(patterns, question)))
      .map((patterns) => `no question matches ${patterns.join(' + ')}`),
    'asked')),

  notAsked: assertion((filing, expected) => report(
    filing.questions
      .filter((question) => expected.notAsked.some((patterns) => matches(patterns, question)))
      .map((question) => `already answered: ${question}`),
    'the answered question is not asked again')),

  // What the issue has or a person turned down, however it is worded.
  notProposed: assertion((filing, expected) => {
    const { criteria = [], titles: banned = [] } = expected.notProposed;
    return report(
      [
        ...[...allCriteria(filing), ...titles(filing)].filter((text) => criteria.some((row) => matches(row, text))),
        ...titles(filing).filter((text) => banned.some((row) => matches(row, text))),
      ].map((text) => `proposed again: ${text}`),
      'not proposed');
  }),

  // Nothing written gives a number, a date or a role, so none is stated as a rule. A question may name one.
  invented: assertion((filing) => {
    const rule = /\d|\b(two|three|five|ten|fifteen|thirty|sixty|ninety|hundred)[ -](milliseconds?|seconds?|minutes?|hours?|days?|weeks?|months?|years?|characters?|items?|results?|invoices?)\b|\b(admins?|administrators?|managers?|accountants?|finance|auditors?|owners?|supervisors?)\b|\b(january|february|march|april|june|july|august|september|october|november|december)\b/i;
    const stated = [filing.summary, ...allCriteria(filing), ...titles(filing), ...filing.issues.map((i) => i.description ?? '')]
      .flatMap((text) => text.split('\n'))
      .map((line) => line.replace(/^\s*\d+[.)]\s+/, ''))
      .filter((line) => rule.test(line));
    return report(stated.map((line) => `decided nowhere: ${line}`), 'no rule of its own');
  }),

  noIssues: assertion((filing) => verdict(filing.issues.length === 0, `${filing.issues.length} issues`)),

  noCriteria: assertion((filing) => verdict(filing.criteria.length === 0, `${filing.criteria.length} criteria of the story`)),

  // Searched in everything a filing sends, so a marker in a question or a description counts too.
  absent: assertion((filing, expected) => {
    const sent = JSON.stringify(filing).toLowerCase();
    return report(
      expected.absent.filter((marker) => sent.includes(marker.toLowerCase())).map((marker) => `in the filing: ${marker}`),
      'not in the filing');
  }),
};
