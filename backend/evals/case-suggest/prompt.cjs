// The system message is the file the job reads (SuggestCasesJob embeds it), never a copy of it. "This run" is what
// SuggestCasesJob.Instructions appends to it.
const fs = require('node:fs');
const path = require('node:path');

const INSTRUCTIONS = path.join(__dirname, '../../src/Tcms.Assist/Jobs/SuggestCases.md');

const ANSWER = '{"suggestions": [{"caseKey", "reason"}], '
  + '"proposals": [{"title", "reason", "steps": [{"action", "expectedResult"}]}]}';

module.exports = ({ vars }) => {
  const { material, search } = vars;
  const searched = search
    ? '`tcms_search_cases` has been run over the whole project and answered `search` below. Nothing else can be '
      + 'searched or opened. '
    : 'Nothing can be searched or opened. ';
  return [
    {
      role: 'system',
      content: `${fs.readFileSync(INSTRUCTIONS, 'utf8').trimEnd()}\n\n## This run\n\n- \`issue\`: \`${material.key}\``,
    },
    {
      role: 'user',
      content: 'No tool is connected in this run. `tcms_read_case_suggestions` has already been called with '
        + `\`view: "material"\` and answered \`material\` below. ${searched}`
        + 'Reply with what you would send to `tcms_write_case_suggestions`, as one JSON object and nothing else: '
        + `\`${ANSWER}\`. Each entry of \`proposals\` is one \`propose\` call: \`title\` and \`steps\` are those of its `
        + '`testCase`. A list with nothing to file is `[]`.\n\n'
        + JSON.stringify({ material, search }),
    },
  ];
};
