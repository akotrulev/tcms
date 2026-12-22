// The system message is the file the job reads (SortIssuesKind embeds it), never a copy of it.
const fs = require('node:fs');
const path = require('node:path');

const INSTRUCTIONS = path.join(__dirname, '../../src/Tcms.Assist/Jobs/SortIssues.md');

module.exports = ({ vars }) => [
  { role: 'system', content: fs.readFileSync(INSTRUCTIONS, 'utf8') },
  {
    role: 'user',
    content: 'No tool is connected in this run. `take` has already been called and answered the JSON below. '
      + 'Reply with the arguments of your `apply` call, `{"results": [...]}`, as JSON and nothing else.\n\n'
      + JSON.stringify(vars.batch),
  },
];
