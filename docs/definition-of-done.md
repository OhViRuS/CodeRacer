# Definition of Done

A change is "done" when all of the following are true:

- [ ] It builds and runs locally (`dotnet build` and `npm run build` both succeed).
- [ ] Code quality checks pass: run `dotnet format CodeRacer.slnx --verify-no-changes` from the repository root (it checks both `CodeRacer.Server` and `CodeRacer.Server.Tests`, like CI), and `npm run lint` and `npm run format:check` from `coderacer.client`. Use `npm run format` to fix frontend formatting issues and resolve all reported issues before opening or updating the pull request.
- [ ] Tests pass: `dotnet test` for the backend and `npm test` from `coderacer.client` for the frontend. The CI checks on the pull request (backend tests, frontend tests, formatting) must be green.
- [ ] It has been reviewed and tested - manually at minimum, with an automated test where one makes sense.
- [ ] It is merged to `main` via a pull request, not pushed directly.
- [ ] It matches the pull request template's checklist.
- [ ] Any relevant docs (`README.md`, `ROADMAP.md`) are updated in the same pull request, not left for later.

"Works on my machine" is not done. If it isn't merged and documented, it isn't done.