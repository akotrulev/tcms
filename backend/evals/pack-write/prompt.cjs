// The system message is the file the job reads (WritePackJob embeds it), never a copy of it. "This run" is what
// WritePackJob.Instructions appends to it.
const fs = require('node:fs');
const path = require('node:path');

const INSTRUCTIONS = path.join(__dirname, '../../src/Tcms.Assist/Jobs/WritePack.md');
const RELEASE = '0193f000-0000-7000-8000-0000000e1001';
const AREA = '0193f000-0000-7000-8000-0000000e1002';

module.exports = ({ vars }) => [
  {
    role: 'system',
    content: `${fs.readFileSync(INSTRUCTIONS, 'utf8').trimEnd()}\n\n## This run\n\n`
      + `- \`release\`: \`${RELEASE}\`\n- \`area\`: \`${AREA}\`\n- \`part\`: \`1\``,
  },
  {
    role: 'user',
    content: 'No tool is connected in this run. `tcms_read_pack` has already been called with `view: "material"` and '
      + 'answered the JSON below, which holds one issue. Reply with the arguments of your `tcms_write_pack` call for '
      + 'it, as one JSON object and nothing else.\n\n'
      + JSON.stringify({ issues: [vars.issue] }),
  },
];

module.exports.RELEASE = RELEASE;
