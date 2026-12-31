# Floor Zero

An AI company as a living office. You are the CEO and write to the CTO. The CTO hands the work to managers and specialists, and you watch all of them at work.

That is the goal. **It is early and not ready for use.** The program and its page speak German.

## What works today

- **Sessions from the command line.** Floor Zero runs Claude Code in a git worktree of its own for each order and saves the work there as commits. An interrupted session can be resumed.
- **A guard.** It reads every command of an agent before it runs. What is risky is stopped or waits for your yes or no on the command line. It has limits, see below.
- **One Claude account.** When its limit is full, the work pauses. Once the limit is free again, you go on with `resume`. An API key is optional and only finishes or saves what is under way, for at most 5 dollars a run.
- **The office in 3D and the views around it,** with an invented company to look at.

## What does not work yet

- The page of the real program opens and connects, but nobody except you is in the office and the views get no data. Chat, approvals and settings in the page do nothing there.
- The rules of the company, such as orders, reviews, plans and questions, are written and tested, but the program does not use them yet. There is no CTO to write to.
- Setup and sessions need Windows. The code also builds on Linux.

## What the guard cannot do

It protects against accidents, not against a program that an agent writes on purpose. It judges the command, not what the started program then does, for example a script, a package from the internet, `npm run` or a test. Such a program runs with your rights and could read your data. Only a Windows user of its own for the agents would be a real wall. Until then, give them only projects and packages you trust, and read an approval before you say yes.

## Look at the office

This needs the .NET SDK 11.0.100 or a later 11.0, and Node 26:

```
cd web
npm ci
npm run dev -- --mode sample
```

Open the address it prints, usually `http://127.0.0.1:5173`. Next to the name it says "Beispielfirma". The people and their work are invented, nothing is saved and Claude is not started. The radio is the one thing that goes online, and only when you turn it on. The built program does not contain this company.

## Build and test

```
cd web
npm ci
npm run check
npm run build
npm test
cd ..
dotnet build
dotnet test
```

The page is optional, `dotnet build` takes it in when it is there. The browser tests use the installed Chrome. Database tests need MariaDB 10.11 and a connection string in `FLOORZERO_TEST_DB`, without it they are skipped. Do not clone into the temp folder, some tests of the guard fail there.

## Set it up

You need Windows, a MariaDB database and the native version of Claude Code. Use a real console such as PowerShell:

```
dotnet run --project src/FloorZero.Host -- setup
```

It asks for everything it needs. The connection and the API key are stored encrypted for your Windows user, everything else is in `settings.json` below `%LOCALAPPDATA%\FloorZero`. You sign in to Claude yourself, Floor Zero never reads that sign-in.

After that, `run --repo <folder> --text <order>` starts an order. `dotnet run --project src/FloorZero.Host` without a command lists all commands.

## License

The source is visible but not open source. You may read it, not use it, see [LICENSE.md](LICENSE.md). The libraries and fonts have licenses of their own, see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

Claude and Claude Code are products of Anthropic. Floor Zero is not affiliated with or endorsed by Anthropic.
