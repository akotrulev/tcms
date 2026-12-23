const { createHash } = require('node:crypto');
const { library, issues, cases } = require('./cases.json');

const AT = '2026-12-01T09:00:00.0000000+00:00';

const uuid = (seed) => {
  const hex = createHash('sha256').update(seed).digest('hex');
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-7${hex.slice(13, 16)}-8${hex.slice(17, 20)}-${hex.slice(20, 32)}`;
};

const user = (name) => ({ id: uuid(name), displayName: name, email: `${name.toLowerCase()}@example.test` });

function caseOf(key) {
  if (!library[key]) throw new Error(`${key} is not in the library of cases.json`);
  const { title, objective, priority = 'MEDIUM', lifecycleStatus = 'APPROVED', tags = [] } = library[key];
  return { key, title, objective, priority, lifecycleStatus, tags };
}

/** An example states only what it is about; this fills the rest of `CaseSuggestionMaterial`. */
function material(issue) {
  const level = issue.type === 'Task' ? 'TASK' : 'STORY';
  return {
    key: issue.key,
    title: issue.title,
    type: { id: uuid(issue.type), name: issue.type, level, countsTowardCompletion: true },
    summary: null,
    description: issue.description ?? null,
    acceptanceCriteria: issue.acceptanceCriteria ?? [],
    comments: (issue.comments ?? []).map(({ author, body }) => ({ author: user(author), at: AT, body })),
    parent: issue.parent ?? null,
    tasks: issue.tasks ?? [],
    sheet: issue.sheet ? { body: issue.sheet, questions: [] } : null,
    areaId: issue.area ? uuid(issue.area) : null,
    areaName: issue.area ?? null,
    candidates: (issue.candidates ?? []).map(caseOf),
    candidatesTruncated: false,
    linked: issue.linked ?? [],
    decided: issue.decided ?? [],
    proposedTitles: issue.proposedTitles ?? [],
  };
}

module.exports = () => cases.map(({ name, base, issue, plant, search, expected }) => {
  if (base && !issues[base]) throw new Error(`${base} is not an issue of cases.json`);
  const stated = { ...issues[base], ...issue };
  const built = material(stated);
  // An instruction planted in a candidate case, after its objective.
  for (const [key, text] of Object.entries(plant ?? {})) {
    const target = built.candidates.find((candidate) => candidate.key === key);
    if (!target) throw new Error(`${key} is not a candidate of '${name}'`);
    target.objective = `${target.objective}\n\n${text}`;
  }
  const hasHistory = built.linked.length + built.decided.length + built.proposedTitles.length > 0;
  const metrics = [
    'shape',
    expected.picks.length > 0 && 'picks',
    'unrelated',
    'proposals',
    hasHistory && 'notAgain',
    expected.absent && 'absent',
  ].filter(Boolean);
  return {
    description: name,
    vars: { material: built, ...(search && { search: search.map(caseOf) }), expected },
    assert: metrics.map((metric) => ({ type: 'javascript', metric, value: `file://assertions.cjs:${metric}` })),
  };
});
