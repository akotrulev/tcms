// The system message is the file the job reads (RefineStoryJob embeds it), never a copy of it, and nothing is appended
// to it. The job's input and what the run's reads would answer make the user message.
const fs = require('node:fs');
const path = require('node:path');

const INSTRUCTIONS = path.join(__dirname, '../../src/Tcms.Assist/Jobs/RefineStory.md');

module.exports = ({ vars }) => {
  const { input, material, proposal, page } = vars;
  const issue = input.issueKey;
  const reads = [
    `\`tcms_read_refinement\` with \`issue: "${issue}"\` and \`view: "material"\` answered:\n${JSON.stringify(material)}`,
  ];
  if (proposal) {
    reads.push(`\`tcms_read_refinement\` with \`view: "proposal"\` answered:\n${JSON.stringify(proposal)}`);
  }
  if (page) {
    reads.push(`\`tcms_open_doc_page\` for the linked page "${page.title}" answered:\n${page.text}`);
  }

  return [
    { role: 'system', content: fs.readFileSync(INSTRUCTIONS, 'utf8').trimEnd() },
    {
      role: 'user',
      content: `${JSON.stringify(input)}\n\nNo tool is connected in this run. The reads have already been made.\n\n`
        + `${reads.join('\n\n')}\n\nReply with the arguments of your one \`tcms_write_refinement\` call, as one JSON `
        + 'object and nothing else.',
    },
  ];
};
