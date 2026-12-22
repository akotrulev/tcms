// AC21: the run fails when area or audience is right for less than 80% of the answers.
const THRESHOLD = 0.8;
const GATED = ['area', 'audience'];
const REPORTED = ['stack', 'summary'];

module.exports.afterAll = ({ results }) => {
  // An answer that errored has no score and counts as a miss.
  const rate = (metric) => results.filter((r) => r.namedScores?.[metric] === 1).length / results.length;
  const lines = [...GATED, ...REPORTED].map((metric) => {
    const gate = !GATED.includes(metric) ? 'reported only' : rate(metric) >= THRESHOLD ? 'passed' : 'FAILED';
    return `  ${metric.padEnd(9)} ${(rate(metric) * 100).toFixed(1)}%  ${gate}`;
  });
  console.log(`\nSorting gate, ${results.length} answers, threshold ${THRESHOLD * 100}%:\n${lines.join('\n')}`);
  if (results.length === 0 || GATED.some((metric) => !(rate(metric) >= THRESHOLD))) process.exitCode = 100;
};
