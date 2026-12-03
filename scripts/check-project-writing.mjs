import { execFileSync } from "node:child_process";
import { readFile } from "node:fs/promises";
import { checkWriting, writingWarnings } from "./check-writing.mjs";

const specification = "docs/specifications/kynex-v0.5.md";
const approvedRevision = "2dc216caf1881e65e00944cb21d5bb588d6ba0ec";
const approvedText = execFileSync("git", ["show", `${approvedRevision}:${specification}`], {
  encoding: "utf8",
});

// The bootstrap normalizes dashes in the approved text for the repository dash check.
const normalizedText = approvedText.replaceAll(" \u2014 ", ": ").replaceAll("\u2013", "-");
const currentText = await readFile(specification, "utf8");
const { checked, warnings } = await checkWriting(".");
const existingWarnings = currentText === normalizedText ? writingWarnings(specification, normalizedText) : [];
const existing = new Set(existingWarnings);
const failures = warnings.filter(warning => !existing.has(warning));

for (const failure of failures) console.error(failure);
console.log(`${checked} Markdown file(s) checked. ${failures.length} problem(s).`);
if (existingWarnings.length > 0) {
  console.log(`Approved v0.5 specification: ${existingWarnings.length} existing problem(s).`);
}
if (failures.length > 0) process.exitCode = 1;
