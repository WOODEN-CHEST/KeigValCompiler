# AGENTS.md

Guidance for AI agents working in this repository. Read this file first, then the
document in [`agents/`](agents/) that matches your task.

## What this project is

**KeigValCompiler** compiles **KGVL** (KeigVal Language), a statically typed,
C#-like language, into **Minecraft Java Edition datapacks**.

The point of the project is to let you write ordinary object-oriented code
(classes, generics, properties, exceptions) and have it lowered onto Minecraft's
command system, which offers none of those things. The backend must synthesise
objects, a call stack, and arithmetic out of scoreboards, storage NBT and
`.mcfunction` files.

There is generally no backwards-compatibility obligation unless it's a change that does very little compared
to how much it breaks.


## Build and run

```bash
dotnet build                       # from repository root
dotnet run --project KeigValCompiler -- <project dir> [settings]
dotnet run --project KeigValCompiler -- <source dir> --check-only   # check code, write nothing
dotnet run --project KeigValCompiler -- --help    # every argument the compiler accepts
dotnet run --project KeigValCompilerTest          # every test; arguments pick testers by name
```

A project's settings come from its `kgvl-project.json` and from the command line, which overrides the file
(`spec/kgvl-project-json.md`, `spec/arguments.md`); the datapack is written into `<output directory>/<name>`,
`build/<name>` in the project's directory by default.

Paths may be relative to the working directory.

Both projects target **net10.0**. There are **zero external dependencies** — no
NuGet packages in either `.csproj`. Keep it that way unless the agreed
otherwise; a compiler with no dependencies is a deliberate property of this
project, not an accident.

`tests/test.kgvl` is the parser fixture: a KGVL file which, once the parser is
complete, must parse with zero errors. It does so today, and must keep doing so —
treat a new parse error there as a regression. It names types it never declares,
so run it with `--parse-only`.

`tests-errors/recovery.kgvl` is the opposite fixture: every error in it is
deliberate, and it exists to check that the compiler reports all of them in one
run rather than stopping at the first. Its header comment lists what it should
produce. It sits outside `tests/` because a source directory is read
recursively. `tests-resolution/` and `tests-resolution-errors/` are the same
pair for the resolver: the first must compile with zero errors, and the second
must report what its header lists. `tests-declaration-errors/` is a second
error fixture for the resolver, for its checks of declarations, with each file's
header listing what that file reports. `tests-bodies/` and `tests-body-errors/`
are the pair for function bodies, each error compared with what C# reports. Those fixtures are compiled with
`--check-only`, as they have no settings. `tests-projects/` holds whole projects, each compiled from a copy made in a
temporary directory, at `tests-projects/<project>` there, so that nothing is written into the repository. A project
has to report what the headers of its `.kgvl` files and its `kgvl-project.json` list, and nothing else; an entry with
no line, as `PJ error 16`, lists a message with no place. One with an `expected` directory also has to compile into
exactly the datapack that directory holds, file by file, written into `build/`, which may already hold what an older
build left there, and one whose headers list an error has to leave every file as it was. A project's `arguments.txt`
gives more command-line arguments, one a line; the compiler runs with the copy as its working directory, so a
relative path among them stays in the copy (an absolute one would not).

`KeigValCompilerTest` runs them all: it compiles each fixture directory in
process and compares every message, by line, category and code, with what the
headers list, and checks the counts the headers state. It also checks the
semantic type model against `KeigValCompilerTest/TypeModel/model.kgvl`, the
limits on how deeply base lists and constants may wait on each other, and the
limit on how deeply code may be nested. It exits
with 1 when anything fails. A header is the contract: change it with the
fixture, never to make a run pass. `NumberProviderTester` checks the provider
model against the game's semantics, `DatapackCommandTester` the exact text of
the datapack model's commands, the lines a text too long for one `say` is cut
into, what they cost of the command quota, the names
`DatapackWriter` gives what they refer to, and the build's identifier it works
out, `DecimalTableTester` the decimal tables'
constants against values to sixty digits, and `TwoIntDecimalTester` checks
`TwoIntDecimal`'s operations and `Sqrt` against exact arithmetic, `Cbrt` against
exact cube roots, and `RootN`, `Pow`, `Exp10`, `Exp`, the logarithms, the
trigonometric functions and their inverses, and the hyperbolic functions against
values to sixty digits.

## Rules

1. **Match the existing code style exactly.** Read
   [`agents/code-style.md`](agents/code-style.md) *before* writing any C#. Code
   that does not match will be rejected.
2. **Build before you claim anything works.** Run `dotnet build` and report the
   real result.
3. **Do not invent language semantics.** If a KGVL feature is undefined, ask
   rather than deciding. See [`agents/language.md`](agents/language.md).
4. **Do not "fix" unrelated warnings or reformat untouched code.** The warning
   list is known. Drive-by changes bury the real diff.
5. **Do not delete commented-out code** without asking.
6. **Leave stubs honest.** An unfinished method should `throw new
   NotImplementedException()`, not silently return a wrong value or do nothing.
   Empty method bodies that pretend to succeed have already cost this project
   real debugging time.
7. **Do not run git commands which mutate files.** Those will be run by me manually. Commands which only query
   contents, history, changes or are read-only are fine.
8. **Do not write current tasks or decisions or any temporary info in documents, the spec or source code**.
   Tasks which are planned with steps are often local only, meaning they make no sense to other developers.
   Code should not contain comments detailing decisions, and should not contain decision dates or their "numbers".
   The code should be written so that anyone can pick it up without having to sort through 
   "decision xyz done on date abc as step G7 of plan cfg".
   Keep open questions out of the code and documentation out as well, allow only in private git ignored files.
9. **Cap memory and time when running anything on large or generated input.** Work in the compiler can grow
   exponentially with how deeply code is nested, as generation's writing of nested branches and loops can, and a test
   on deeply nested generated code can then use up the machine's memory and crash it. Run the compiler, the tests and
   scripts on such input under a cap, as in
   `systemd-run --user --scope -p MemoryMax=8G -p MemorySwapMax=0 timeout 600 <command>` (`ulimit -v` does not work
   for dotnet, which reserves far more address space than it uses). Grow a stress input a step at a time, and stop
   when the time or memory doubles from one step to the next: that is the growth to find, not to push further.

## Documents

| File | Read it when |
|---|---|
| [`agents/code-style.md`](agents/code-style.md) | Before writing or editing any C#. Always. |
| [`agents/architecture.md`](agents/architecture.md) | You are changing the compiler: where each stage and part lives, and the rules between them. |
| [`agents/language.md`](agents/language.md) | You are touching language syntax, semantics, or the datapack target. |
| [`agents/minecraft-quirks.md`](agents/minecraft-quirks.md) | Implementing the writing of Minecraft commands (it specified things to know about them.) |

Keep these documents short.