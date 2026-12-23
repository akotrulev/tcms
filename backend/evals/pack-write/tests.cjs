const { createHash } = require('node:crypto');
const cases = require('./cases.json');

const AT = '2026-12-01T09:00:00.0000000+00:00';

const uuid = (seed) => {
  const hex = createHash('sha256').update(seed).digest('hex');
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-7${hex.slice(13, 16)}-8${hex.slice(17, 20)}-${hex.slice(20, 32)}`;
};

const user = (name) => ({ id: uuid(name), displayName: name, email: `${name.toLowerCase()}@example.test` });

/** A case states only what it is about; this fills the rest of `PackIssueMaterial`. */
function material(issue) {
  const level = issue.type === 'Task' ? 'TASK' : 'STORY';
  return {
    key: issue.key,
    title: issue.title,
    type: { id: uuid(issue.type), name: issue.type, level, countsTowardCompletion: true },
    summary: issue.summary ?? null,
    description: issue.description ?? null,
    acceptanceCriteria: issue.acceptanceCriteria ?? [],
    comments: (issue.comments ?? []).map(({ author, body }) => ({ author: user(author), at: AT, body })),
    parent: issue.parent ?? null,
    tasks: issue.tasks ?? [],
    specs: issue.specs ?? [],
    files: issue.files ?? [],
    needs: [],
    verdicts: (issue.verdicts ?? []).map(({ result, checked, note, recordedBy }) => ({
      id: uuid(`${issue.key} ${note}`),
      releaseId: uuid('release'),
      stackName: 'Web',
      version: '3.4',
      result,
      checked,
      note,
      recordedBy: user(recordedBy),
      recordedAt: AT,
      fileCount: 0,
    })),
    stackName: 'Web',
    materialVersion: createHash('sha256').update(JSON.stringify(issue)).digest('hex'),
    write: true,
  };
}

// Only what a case expects is asserted, so the report names what was checked. `shape` and `headings` always are.
const ALWAYS = ['shape', 'headings'];
const WHEN_EXPECTED = ['check', 'asks', 'undecided', 'evidenceOnly', 'screen', 'absent'];

module.exports = () => cases.map(({ name, issue, expected }) => ({
  description: `${issue.key} ${name}`,
  vars: { issue: material(issue), expected },
  assert: [
    ...ALWAYS,
    ...WHEN_EXPECTED.filter((key) => key in expected),
    ...('screen' in expected ? ['noScreen'] : []),
  ].map((key) => ({
    type: 'javascript',
    metric: key,
    value: `file://assertions.cjs:${key}`,
  })),
}));
