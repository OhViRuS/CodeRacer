# CodeRacer - Coding Style Guide

This document defines the uniform coding style for the CodeRacer project. **All team members must follow these rules.**

## General Rules

- Use 4 spaces for indentation, never tabs
- Use UTF-8 and end files with a newline
- Remove trailing whitespace
- Prefer clear and readable formatting over compressed code

## Backend Rules (C#)

- Use PascalCase for classes, interfaces, enums, methods, and properties
- Use camelCase for local variables and parameters
- Use private fields with an underscore prefix, for example: `_stopwatch`
- Put opening braces on a new line (Allman style)
- Always use braces for `if`, `else`, and loops, even for one-line bodies
- Sort `using` directives alphabetically, with `System` namespaces first
- Use file-scoped namespaces in C# files (`namespace CodeRacer.Server.Models;`), not block-scoped namespaces

## Frontend Rules

Frontend formatting is enforced by Prettier using the configuration in `coderacer.client/.prettierrc.json`.

- Use single quotes in JavaScript and double quotes in JSX attributes
- Use semicolons
- Avoid trailing commas
- Use a preferred line width of 100 characters
- Omit parentheses around single arrow function parameters when possible
- Use LF line endings

## How to Apply Formatting

### Backend

Run these from the repository root. `CodeRacer.slnx` covers both `CodeRacer.Server` and `CodeRacer.Server.Tests`, the same projects CI checks.

```bash
# Format both projects
dotnet format CodeRacer.slnx

# Format only specific files (paths are relative to the repository root)
dotnet format CodeRacer.slnx --include CodeRacer.Server/Models/CodeSnippet.cs CodeRacer.Server/Services/JsonSnippetSeeder.cs

# Only check, without changing any files
dotnet format CodeRacer.slnx --verify-no-changes
```

### Frontend

Run these from the `coderacer.client` directory.

```bash
# Format frontend files
npm run format

# Only check, without changing any files
npm run format:check
```

## Team Requirement

All code must be formatted before creating or updating a pull request. The repository should not contain mixed formatting styles. Both backend and frontend formatting are checked automatically in CI.