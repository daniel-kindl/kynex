import { checkWriting } from "./check-writing.mjs";

const { checked, warnings } = await checkWriting(".");

for (const warning of warnings) console.error(warning);
console.log(`${checked} Markdown file(s) checked. ${warnings.length} problem(s).`);
if (warnings.length > 0) process.exitCode = 1;
