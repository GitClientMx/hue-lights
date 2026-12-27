# Instructions for coding agents

hue-lights is a Windows desktop app with XAML. It was started with WPF (C# · .NET).

## Commands

- Build: `dotnet build -p:EnableWindowsTargeting=true`
- Test: `dotnet test -p:EnableWindowsTargeting=true`

## Rules

- Run the tests before you say a change is done, and fix what fails instead of skipping it.
- Keep changes small and in the style of the code around them.
- Never put real secrets in the code, the tests or the fixtures.
