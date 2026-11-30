---
name: update-context
description: update-context
disable-model-invocation: true
---
mode: agent
description: Analyze the entire Visual Studio solution, including all projects, folders, classes, interfaces, services, dependencies, and configurations.

Compare the current code implementation with the existing Markdown context files in the .github folder and with other context.md files in the repository.

Update the documentation so that it accurately reflects the current implementation.

Requirements:

Do not invent features or components that do not exist in the code.
Identify the actual solution architecture and relationships between projects.
Update the description of each project's responsibilities.
Document important classes, services, interfaces, and flows.
Identify dependencies and integration between components.
Preserve existing information that is still valid.
Remove outdated or incorrect information.
Do not modify source files, code, or project configurations.
Do not delete Markdown files without asking for confirmation.
At the end, provide a list of updated files and a summary of the changes.

The goal is for the documentation to continuously represent the actual state of the code, rather than a historical description of the project.

Everything must be written in English. Do not use any other language anywhere.
