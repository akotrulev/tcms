const { createHash } = require('node:crypto');
const cases = require('./cases.json');

const AT = '2026-12-01T09:00:00.0000000+00:00';

const uuid = (seed) => {
  const hex = createHash('sha256').update(seed).digest('hex');
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-7${hex.slice(13, 16)}-8${hex.slice(17, 20)}-${hex.slice(20, 32)}`;
};

const user = (name) => ({ id: uuid(name), displayName: name, email: `${name.toLowerCase()}@example.test` });

/** The child types of each level: a story breaks into sub-tasks, an epic into stories and tasks of one stack. */
const TYPES = {
  STORY: [{ name: 'Sub-task', needsStack: true }],
  EPIC: [{ name: 'Story', needsStack: false }, { name: 'Task', needsStack: true }],
};

/** `RefinementMaterial`, from the little a case states. */
function material(issue, waiting) {
  const level = issue.level ?? 'STORY';
  return {
    key: issue.key,
    title: issue.title,
    typeName: level === 'EPIC' ? 'Epic' : 'Story',
    level,
    description: issue.description ?? null,
    criteria: issue.criteria ?? [],
    comments: (issue.comments ?? []).map(({ author, body }) => ({ author: user(author), at: AT, body })),
    parent: null,
    children: (issue.children ?? []).map((child) => ({ typeName: 'Sub-task', status: 'To do', ...child })),
    allowedTypes: TYPES[level],
    stacks: issue.stacks ?? ['Backend', 'Frontend'],
    pages: issue.page ? [{ id: uuid(issue.page.title), title: issue.page.title }] : [],
    accepted: issue.accepted ?? [],
    rejected: issue.rejected ?? [],
    waiting: waiting.map((item) => item.title),
  };
}

/** `Refinement`, what `view: "proposal"` answers. A waiting item with a stack is an issue, one without a criterion. */
function proposal(issue, waiting) {
  const id = (title) => uuid(`${issue.key} ${title}`);
  return {
    refinable: true,
    blockedBy: null,
    latest: {
      proposalId: uuid(`${issue.key} round 1`),
      round: 1,
      summary: null,
      questions: issue.questions ?? [],
      createdAt: AT,
      createdBy: user('Milo'),
      byAssistant: false,
    },
    waiting: waiting.map(({ title, stack, description, criteria, needs }) => ({
      id: id(title),
      kind: stack ? 'ISSUE' : 'CRITERION',
      title,
      description: description ?? null,
      type: stack ? { id: uuid('Sub-task'), name: 'Sub-task', level: 'TASK', countsTowardCompletion: true } : null,
      stack: stack ? { id: uuid(stack), name: stack } : null,
      criteria: criteria ?? [],
      needs: (needs ?? []).map((needed) => ({ itemId: id(needed), issueKey: null, title: needed })),
    })),
    acceptedCount: (issue.accepted ?? []).length,
    rejectedCount: (issue.rejected ?? []).length,
    rejected: issue.rejected ?? [],
  };
}

// The rules every filing keeps, then only what an example expects, so the report names what was checked.
const ALWAYS = ['shape', 'types', 'stacks', 'needs', 'limits', 'repeats'];
const WHEN_EXPECTED = ['holds', 'separate', 'linked', 'asks', 'notAsked', 'notProposed', 'invented', 'noIssues', 'noCriteria', 'absent'];

module.exports = () => cases.map(({ name, tp, note, issue, waiting = [], expected }) => ({
  description: `${tp.join(' ')} ${issue.key} ${name}`,
  vars: {
    input: note ? { issueKey: issue.key, note } : { issueKey: issue.key },
    material: material(issue, waiting),
    // Left out, not null, when there is none: a var cannot be null.
    ...(waiting.length > 0 && { proposal: proposal(issue, waiting) }),
    ...(issue.page && { page: issue.page }),
    expected,
  },
  assert: [...ALWAYS, ...WHEN_EXPECTED.filter((key) => key in expected)].map((key) => ({
    type: 'javascript',
    metric: key,
    value: `file://assertions.cjs:${key}`,
  })),
}));
