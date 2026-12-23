// The system message is the file the job reads (WriteDigestJob embeds it), never a copy of it, and nothing is appended
// to it. The job's input and the pages its reads would answer make the user message.
const fs = require('node:fs');
const path = require('node:path');

const INSTRUCTIONS = path.join(__dirname, '../../src/Tcms.Assist/Jobs/WriteDigest.md');

module.exports = ({ vars }) => {
  const { input, reads } = vars;
  const answered = reads.map((read) =>
    `\`tcms_read_home\` with \`view: "activity"\`, \`since: "30d"\` and \`page: ${read.done.page}\` answered:\n`
    + JSON.stringify(read));

  return [
    { role: 'system', content: fs.readFileSync(INSTRUCTIONS, 'utf8').trimEnd() },
    {
      role: 'user',
      content: `${JSON.stringify(input)}\n\nNo tool is connected in this run. The reads have already been made.\n\n`
        + `${answered.join('\n\n')}\n\nReply with the arguments of your one \`tcms_write_digest\` call, as one JSON `
        + 'object and nothing else.',
    },
  ];
};
