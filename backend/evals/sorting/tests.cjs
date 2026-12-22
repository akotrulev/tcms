const { projects, cases } = require('./cases.json');

// One case per issue, a batch of one, so a miss names its issue.
module.exports = () => cases.map(({ name, project, issue, expected }) => ({
  description: `${issue.key} ${name}`,
  vars: { batch: { ...projects[project], remaining: 0, issues: [issue] }, expected },
}));
