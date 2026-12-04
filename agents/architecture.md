# Architecture

How the compiler is built: its stages, where each part lives, and the rules that hold between them. For the language
it compiles, see [`language.md`](language.md); for what the datapacks do, [`spec/`](../spec/).


## Stages

```
kgvl-project.json + command line --read--> ProjectSettings
.kgvl files --parse--> DataPack (the object model) --resolve--> DataPack, every body bound
    --analyse--> the entry point --generate--> DatapackModel --write--> the datapack's files
```

`Compiler.CompilePack` (`Main/Compiler.cs`) runs the stages on a thread of its own with a 64 MB stack, since every
stage walks the tree by recursion. Each stage reports every message it found before the next one starts, and any error
stops the compilation there: a stage run on what a failed one left behind only buries its errors under invented ones.
`--parse-only` stops after parsing and `--check-only` after resolution; neither reads the project's settings.


## Parsing (`Source/Parser/`)

```
PackParser                walks a directory for *.kgvl, the standard library's before the user's
  SourceFileParser        one file
    CommentStripper       removes comments, aware of interpolated strings
    SourceFileRootParser  namespaces and using directives
      MemberParser        types and their members
        StatementParser   function bodies, with ExpressionParser for values
```

`SourceDataParser` is the cursor over a file's text that every parser reads through, and `AbstractParserBase` gives
each one the shared `PackParsingContext`.

Every place the parsers recurse, and every link of a chain they build in a loop, enters a nesting level
(`NestingDepth`, through a `NestingLevel` held in a `using`). Past 512 levels the file is given up with SF 5
(`SourceFileAbortException`), which keeps every later stage within its stack.

Recovery is panic-mode: an error unwinds to the nearest loop over a repeatable construct, which records it and skips to
where the next one could start. Those loops are the file loop in `PackParser`, `SourceFileRootParser.ParseBase`, the
member loop in `MemberParser.ParseExtendableType`, `MemberParser.ParseEnumValues`, and
`StatementParser.ParseStatementBody`, which starts again after the next `;`. Recovery promises only that it ends, that
a file's first error is accurate, and that the code after an error is still read.

The object model is in `Semantician/Member/` (`PackClass`, `PackStruct`, `PackFunction`, `PackField`, ...), with
statements and values in `Member/Code/`. An `Identifier` has the `SourceCodeName` written and, after resolution, a
`ResolvedName` and a `Target`. Resolved names use separators of their own, from `KGVL.cs`: `!` before a function's
parameter types, `&` for an accessor, `%` for an operator, `` ` `` for generic arity and `#` for a generic parameter,
so `Foo` and `Foo<T>` differ. `KGVL.cs` holds every keyword and symbol of the syntax.


## Resolution (`Semantician/Resolver/`)

`FullPackResolver` runs these passes in a fixed order, each relying on what the ones before it set:

1. `NameSpaceResolver`: each namespace, and each member's namespace.
2. `ParentItemResolver`: each member's `ParentItem`, the member holding it.
3. `TypeDeclarationResolver`: names each type and its generic parameters, and reports two types of one name and
   generic parameter count in one place.
4. `KnownTypeResolver`: finds each `LibraryTypes` entry among the library's files and records it in
   `BuiltInTypeRegistry`, which is how `int` finds `KGVL.Int32`.
5. `SignatureResolver`: resolves every type written in a declaration, pointing its `Identifier.Target` at the type or
   generic parameter it names. A type's base list is resolved when first needed, and while it is being resolved the
   type has no bases, as in C#. Base lists waiting on each other more than 100 deep stop resolution with RS 66
   (`ResolutionStoppedException`). `TypeSearcher` looks names up in C#'s order, and `TypeNameResolver` holds the
   lookup and its errors, shared with bodies.
6. `MemberIdentifierResolver`: names every other member. A function's name carries its parameter types.
7. `LibraryBindingResolver`: binds the library's builtin members; see "Standard library".
8. `RecordPropertyResolver`: gives each record a property for each positional parameter it keeps nowhere else.

Then the checks of declarations against C#'s rules: `ModifierChecker`, `ImportChecker`, `MemberPlacementChecker`,
`MemberBodyChecker`, `ParameterChecker`, `OperatorDeclarationChecker`, `InheritanceChecker`, `DeclarationNameChecker`,
`InheritedConstraintResolver` (links an override's or explicit implementation's generic parameters to the constraints
they inherit), `DuplicateSignatureChecker`, `OperatorTypeChecker`, `OverrideChecker`, `InterfaceImplementationChecker`,
`ConstraintChecker`, `FieldTypeChecker`, `StaticClassUsageChecker` and `AccessibilityChecker`. `ModifierChecker` runs
first: a modifier a member may not have is reported and moved to `PackMember.RejectedModifiers`, so that the checks
after it see only what the member may have. Last, `BodyResolver` binds every body.

What the checks share:
- `MemberRelations`: what holds a member, its kind, its access with C#'s defaults applied (`GetEffectiveAccess`),
  whether it is abstract (`IsAbstract`), its parameters and bases, and how messages name it.
- `AccessDomains`: whether a member can be reached from somewhere, and Roslyn's `IsAsRestrictive`. It reads bases
  through an `IBaseTypeSource`: `SignatureResolver` while signatures are resolved, `ResolvedBaseTypes` afterwards.
- `InheritedMembers` and `DeclaredSignatureReader`: C#'s rules for overriding, hiding and explicit implementation,
  comparing members by their `DeclaredSignature`.
- The type model, in `Semantician/Types/`. A `SemanticType` is a `DeclaredType` (a declaration with its type
  arguments, and the type holding it for a nested one), a `GenericParameterType`, the `ErrorType`, or the `VoidType`
  of a call to a function returning nothing, compared by value.
  `SemanticTypeReader` makes one from a resolved name, `TypeSubstitution` replaces generic parameters, `TypeHierarchy`
  answers bases, interfaces, value or reference type and `HasUnknownBases`, and `GenericConstraintReader` gives a
  generic parameter's constraints. `T[]` is `Array<T>` and a value type's `T?` is `Nullable<T>`; a reference type's
  `?` is kept as an annotation and plays no part in whether two types are the same.

What holds after resolution:
- `PackMember.Modifiers` holds only the written modifiers the member may have. Implied ones, such as a default access
  or a `const`'s `static`, are never added: `MemberRelations` answers them.
- A type name that did not resolve keeps a null `Target`, and has been reported. Later passes skip it.
- `PackMember` and `Identifier` compare by `ResolvedName`. Key sets and dictionaries of them by
  `ReferenceEqualityComparer.Instance`, or compare `SemanticType`s.
- A name found through a base keeps the bases the lookup went through, `TypeTargetIdentifier.InheritedThrough` and
  `InheritedPath`, which the type reader needs. Code that resolves type names has to set them as `SignatureResolver`
  does.


## Function bodies (`Semantician/Bound/`, `Semantician/Binding/`)

Resolution makes a separate bound tree from each body, and the parse tree stays as written. A `BoundExpression` has a
`SemanticType`, or none for `null` and `default` alone, and a `ConstantValue` when it is a constant. Every bound node
keeps the parse tree's statement it came from, for its line. A node in which a mistake was reported has errors, and
nothing more is reported about it, and `ErrorType` is the type of a value that could not be bound, so that one mistake
makes one message. A local is a `LocalSymbol`; parameters stay `FunctionParameter`s.

Results are kept on the members: `PackFunction.BoundBody`, `PackField.BoundInitialValue` and `ConstantValue`,
`PackProperty.BoundInitialValue`, `PackEnumerationConstant.Value` and `FunctionParameter.BoundDefaultValue`.

`BodyResolver` binds constant fields first, then enum constants, then parameters' default values, then every other
body, the library's included, which must bind without errors. Bodies are bound even when declarations have errors,
unlike in C#'s compiler. The binding:

- `BodyBindingContext`: what every body shares, and constants, each worked out when first needed. Constants may wait
  on each other at most 100 deep (`MAX_CONSTANT_DEPTH`).
- `BodyBinder`: one body, with what its names depend on, its scopes (`BlockScope`, `ParameterScope`), where its
  messages go, and the overflow context of what it is binding, which `checked` and `unchecked` set for what they
  hold (`BindInOverflowContext`).
- `NameBinder` and `MemberLookup`: names in the order `language.md` gives, and C#'s member lookup, its "Color Color"
  rule and the rule for protected members reached through a value included. A function's name binds to a
  `BoundMethodGroup`, which only a call takes; anywhere else it is a `BoundNotYetSupported`.
- `CallBinder`: calls, as C# binds them. `ArgumentMatcher` finds each argument's parameter, by position or by name,
  in a function's normal or expanded form, and `OverloadResolver.ResolveCall` chooses the function in Roslyn's
  order: the less derived set aside, then static or instance functions the call cannot reach, then failed
  constraints, then the better function member with Roslyn's rules for parameters filled and its tie-breakers. A
  call which finds none reports why in Roslyn's order. A `BoundCall` has an argument for each parameter, in the
  parameters' order, default values and `params` arrays filled in, with the order the arguments are worked out in,
  and how each is passed: an `in` parameter given a variable of its own type without `in` is given the variable, as
  in C#. A default value with a mistake, reported at its declaration, is filled in as its type's default. A call to
  a function returning nothing has the type `VoidType`, which converts to nothing.
- `ExpressionBinder` and `StatementBinder`: values and statements. A condition, of an `if`, a loop or `?:`, converts
  to `bool` as C#'s boolean expressions do (`ExpressionBinder.BindCondition`). The body of an `if` or a loop is a
  `BoundBlock` of its own, braced or not, and a `for` loop's locals are in a scope of their own around its body. A body
  written without braces, which the parse tree records, is a single statement, checked as C# checks it: a declaration
  there is an error (C#'s CS1023), and a lone `;` is warned about (C#'s CS0642) after `if`, `else` and `do`, and after
  the header of a `while` or a `for` only when a block follows it. The values separated by commas in a `for` loop's
  first part, when it declares nothing, and in its last part are bound in the order written, each as a statement. A
  loop's node and the `break` and `continue` statements naming it share its `LoopLabel`, made before its body is
  bound; outside every loop, a jump is a `BoundBadStatement`. As C# binds them, `checked(e)` and `unchecked(e)`
  are e itself, a variable given a value or passed by reference included, and `checked { ... }` is a `BoundBlock`.
  An interpolated string is a `BoundInterpolatedString`, a string; converted to `TextComponent`, it is a
  `BoundInterpolatedComponent` instead, never a constant, holding the same parts in order, each run of text as a
  string literal and each value as bound, and the string it was made from (`Interpolated`). Its values are bound as
  in a string, one with no type of its own converted to object, as C# binds them for a handler which also takes
  object.
- `ConversionClassifier`: C#'s conversions, with the library's builtin conversion operators standing for C#'s
  predefined ones. `ConversionKind.InterpolatedString` is C#'s interpolated string handler conversion, with
  `TextComponent` the one type it goes to: an interpolated string, constant or not, or interpolated strings joined by
  `+` (`ConversionClassifier.IsInterpolatedString`), converts to `TextComponent` by it before any user-defined
  conversion, wherever an implicit conversion is made, casts included. As in C#, it is no standard conversion, and
  where Roslyn gives an interpolated string its type first, the left value of `??` and a parameter's default value,
  it converts as the string it is.
- `OperatorResolver` and `OverloadResolver`: the operator a unary or binary operator runs, and the choice among
  operators and among functions, with C#'s tie-breakers. As in C# 10, for an interpolated string which is not a
  constant, the conversion to `TextComponent` is better than any other; a constant one is a string like any other.
- `ConstantFolder`: constants through conversions and operators, integers as C# folds them, checked unless written
  inside `unchecked`, where they wrap around, and decimals as the datapack computes them.

Every bound operator (`BoundUnaryOperator`, `BoundBinaryOperator`, `BoundIncrementOperator`,
`BoundCompoundAssignment`) and `BoundConversion` records the `OverflowContext` it is written in, for the backend:
`Checked` inside `checked`, and outside both where the project's `checked_arithmetic` makes it the default
(`PackResolutionContext.IsCheckedArithmetic`, false when no settings are read, as under `--check-only`);
`ExplicitlyUnchecked` inside `unchecked`; and `UncheckedByDefault` elsewhere, the standard library's code outside both
included. It changes only the predefined integer and enum operations which can overflow and the explicit conversions
between integer, char and enum types, and `spec/integers.md` compiles explicitly unchecked code apart.

Not bound: `new`, indexing, lambdas, method groups other than called, a call to a generic function written without
type arguments, whose type arguments would be inferred, a call to a value of a delegate type, `nameof`, `typeof`,
switch expressions, events, static members reached through a generic parameter, and the statements `foreach`,
`switch`, `try`, `throw` and `yield`, and `return` in an iterator. Each becomes a `BoundNotYetSupported` or a
`BoundNotYetSupportedStatement`. These count as having errors, so nothing around them is reported and nothing in them
is checked. There is no flow analysis, and no nullable warnings are given.


## Standard library (`library-stubs/`, `Semantician/Library/`)

The library is KGVL source in `library-stubs/`, a directory per namespace and a file per type. The build copies it
beside the compiler, where it is read from unless `--library` names another directory. It is parsed into the same
`DataPack` before the user's code, each file marked by its `SourceFileKind`, and only its files may use `builtin`. Its
errors are reported as usual, with one more saying that the library is at fault.

`library-drafts/` holds library files in the same layout which the compiler does not read: types the compiler does not
implement. A file moves into `library-stubs/` together with the compiler's bindings for it.

A `builtin` member is implemented by the compiler, which knows it by its signature:
- `LibraryTypes` lists every type the compiler knows by name, one line each, with its keyword alias. A builtin member
  can only be on one of them, and `builtin` is not allowed on enums, interfaces or their members.
- `Bindings/` holds a file per family of types, each listed in `DefaultLibraryBindings`, which maps signatures
  (`MemberSignature`, written with `SignatureBuilder`) to an `IntrinsicOperation`. Operand types come from the
  signature, so one operation, such as `Add`, serves every integer type.
- `LibraryBindingTable` holds the bindings, and `LibraryBindingResolver` matches them against the library both ways: a
  builtin member nothing binds, and a binding no member matches, are each an SL error. A matched function's
  `PackFunction.Intrinsic` is its operation.
- The table also holds well-known members (`WellKnownMember`): members the library writes in KGVL which the compiler
  relies on, such as string's `+`. They are found by signature in the same way, and one missing is an SL error.
- The builtin operators and conversions of the types in `LibraryTypes.Predefined`, the numeric types, `bool`, `char`,
  `string`, `object`, arrays and `Nullable<T>`, stand for C#'s predefined ones. Those of any other type, such as
  `TextComponent`'s `+` and its conversion from a string, are that type's own, user-defined ones the compiler
  implements.


## Generation (`Analysis/`, `Generation/`, `Datapack/`)

After resolution, `Compiler.GenerateDataPack` makes the datapack:
- `EntryPointFinder` finds `Main`, as `spec/runtime.md` says, by the `main_class` setting or as the only one a class
  or a structure holds. When none does, each `Main` held by a namespace or an interface is reported where it is.
- `DatapackGenerator` builds a `DatapackModel` with only what the code needs: `Main` and every function of the
  program's it calls, directly or not, from code which can run, each lowered into the intermediate form, given its
  frames, and written as a `DatapackFunction` of its own followed by the functions of its branches and loops, `Main`'s
  first and the others in the order first called, and then `RuntimeWriter` writes the runtime around them. The load
  operation handles the command limit, the project's `command_limit`, unless the program is bounded, no function it
  runs holding a loop or making a call which can lead back into it (`CallGraph`), and its bound, the most a call of
  `Main`'s function can cost of the command quota as if every test passed (`CommandQuotaBound`), is within both the
  limit and the game rule's default, 65,536, which the compiler takes as the world's limit. What C# runs before a
  function the datapack runs, initializing the type holding it, is a GN message: its static constructor, and the
  starting values of its static fields and properties which are not constants.
- `RuntimeWriter` writes the runtime of `spec/runtime.md`. Without the limit handled, when the commands use no register
  and no storage (`DatapackUses`), the load tag runs `Main`'s function alone. Otherwise the load tag runs a start
  function, `Main`'s and an end function, each a top-level execution of its own, and the model holds the start
  function first and the end function last: the start function removes and adds the objective of every register the
  commands use, since one a run left behind keeps its scores, sets the registers of the `ConstantPool`, and sets the
  stack, `Stack`, to an empty list when the commands use it; the end function removes the objectives, the stack and
  the compound of `MessageTextPlaces` the commands use. With the limit handled, the load tag runs a start, a middle,
  a raising and an end function, each ending at once while the storage's `Stopped` holds the build's identifier. The
  start function removes another build's `Stopped` and `StoppedBy`, saves `max_command_sequence_length` in
  `SavedMaxSequenceLength` unless a run which did not end saved it already, sets the rule to the limit, which the
  functions after it run with, at least 256 (`ProjectFileSyntax.MIN_COMMAND_LIMIT`), removes and adds the objective
  of the completion flag, a register of its own, and sets the flag to 0 last: only what the world's own limit, which
  it runs under, allows whatever the program's size. The middle function, as `spec/runtime.md`'s main load function,
  prepares as above for the program's registers and storage, under the project's limit, then calls `Main`'s and sets
  the flag to 1. The raising function sets the rule, when `SavedMaxSequenceLength` holds the
  world's value, to one more than the end function's bound (`CommandQuotaBound`, at most `int.MaxValue`), the most it
  can cost, which it then runs with however long its cleanup is, one more as the game logs an execution using up its
  quota exactly as stopped; with the value not saved it changes nothing, so that the end
  function can always restore what it finds. The end function first restores the rule, by a macro function reading
  `SavedMaxSequenceLength`, whose line costs one command, which fails, changing nothing, when nothing is saved, and
  removes that; then, when the flag is still 0, which a run stopped by the limit, or by its queue passing 10,000,000
  commands, leaves it, it says the uncaught exception `CommandSequenceLengthLimitReached`, naming both and the admin
  function `resume`, and sets `Stopped` to the build's identifier and `StoppedBy` to the exception; last it runs the
  cleanup, which removes every objective and every root of the storage the program uses, the mark kept. After the
  program's functions the model holds the middle function, the raising function, the end function, the crash, the
  cleanup and the restoring macro function, then the halt, a finishing function for each of `stop`, `kill` and
  `uninstall`, and the admin functions. Those three run under the world's own limit, so each sets the mark at once,
  `StoppedBy` naming it, runs the halt, and schedules its finishing function for the next tick. The halt clears the
  schedules of the load tag's four functions and of the finishing functions, saves the rule as the start function
  does, and raises it to one more than the largest finishing function's bound, never lowering it, since all other code
  runs under it until the next tick: the rule's value is compared in an objective of its own, added and removed around
  the comparison. A finishing function restores the rule, runs the cleanup, removes the mark for `uninstall`, and says
  what was done. `status` answers the operator with `tellraw @s` and returns 2 when stopped and 0 otherwise; `resume`
  removes the mark, clears the finishing functions' schedules, schedules the load tag's four functions for the next
  tick in their order, and says so. The texts name the datapack by its namespace and an admin function by its
  identifier (`DatapackNames.GetAdminFunction`, which the writer names admin functions with too), as text known when
  compiling: a text longer than one message is several `say` lines (`SayCommand.CreateLines`).
- The intermediate form, `Generation/Lowered/`, is a tree over registers which keeps the code's control flow, every
  read and write of a register named in it: each `LoweredStatement` names the registers it reads and those it gives a
  value, and a statement holding blocks names only what it does itself. A `LoweredFunction` holds its `PackFunction`,
  a `Register` of its own for each parameter passed by value and each local of a type a score holds, `int`, or `bool`
  as 1 or 0, its temporaries, the returned value and outcome registers its datapack functions tell each other with,
  whether it returns a value, a bool among them, and its body, a `LoweredBlock` of `LoweredStatement`s: `LoweredSet` a
  register to a constant, `LoweredCopy` one into another, `LoweredAdd` a constant (a negative one removes),
  `LoweredOperation` (`+=`, `-=` or `*=` of two registers), `LoweredSetCondition` a register to a condition's truth,
  `LoweredSendMessage`, which reads the registers its message's score parts show and the bools it shows as their text,
  `LoweredCall` of a `LoweredFunction`, with its arguments block, which gives the parameters their values right before
  the call and holds no call, and the register its value goes into, if any; `LoweredIf` with a then and an else block,
  `LoweredLoop` with a block working out its condition, its condition (none for one known when compiling, always true
  or, for a `do`, always false), its body and a `for`'s iterators, and a `LoweredLoopLabel` which its `LoweredBreak`
  and `LoweredContinue` name; `LoweredReturn` of a register, a constant or nothing; and the frame statements:
  `LoweredPushFrame`, `LoweredSave` and `LoweredRestore` of a register under a key of the current frame, and
  `LoweredPopFrame`. A `LoweredCondition` tests registers: `LoweredComparison` of two, `LoweredRangeTest` of one
  against constants, and `LoweredNot`, `LoweredAllOf` and `LoweredAnyOf`. A constant an operation needs as a score is
  a register of the program's one `ConstantPool`.
- `ProgramLowerer` lowers `Main`, and each function a call the compiler turns into commands calls, when that call is
  first met, before going on with the function calling it, so that every function a call's arguments call is lowered,
  or being lowered, when the call is. A call is turned into commands when it calls a static function of the
  program's code, with a body, whose parameters are passed by value and of types a score holds, and which returns
  nothing or a value of such a type; any other, but for the library's message sends, is a GN message at its line.
- `FunctionLowerer` lowers a bound body statement by statement, over its `FunctionRegisters`, keeping its shape:
  blocks, local declarations, statements giving a local or a parameter a value, calls, of the program's functions and
  those sending a message to the server, which the `MessageLowerer` lowers, `if` and `else`, `while`, `do` and `for`,
  a `for`'s first part before the loop, `break`, `continue`, and `return` anywhere, a `return` with no value as the
  function's last statement needing nothing. A condition known when compiling picks its code: a branch never taken, a
  `while` or a `for` whose condition is always false, and code after a statement which never reaches its end are
  lowered for what they report and dropped, and a `do` whose condition is always false and which neither breaks nor
  continues is its body. `PathAnalysis` gives how the paths through a lowered block or statement end (`PathEnds`): by
  reaching its end, by returning, or by `break` or `continue` of the loop around it. `EndReachability` works out on
  the bound body, as C# does, with only C#'s constants ruling a way out, whether a function returning a value can
  reach its body's end, which is a GN message at the function's declaration, as the parse tree keeps no place for a
  body's end. A temporary serves one statement, and is free for the statements after it. `ValueLowerer` lowers `int`
  and `bool` values as `spec/integers.md` compiles short unchecked code, every operation a scoreboard operation: from
  left to right, as C# works them out, a variable an operand reads copied first when an operand after it gives the
  variable a value; straight into the register a value goes to, in place for `x = x + 1`, and through a temporary when
  what is worked out later reads that register's variable. A bool an operator works out is a condition, kept as any-of
  of all-ofs of single tests, and put into a register only where a value is needed. `&&` and `||` decide when
  compiling when the left side's value is known, test their right side with the left when it gives no variable a value
  and calls nothing, and otherwise run it by a `LoweredIf` testing the left side's value, kept in a temporary which
  the right side's then replaces; `?:` is a `LoweredIf` putting the value it picks into its register. A call's
  arguments are worked out in the order written: one which calls a function or gives a variable a value where it is
  written, into its parameter, unless what is worked out after it can call a function leading to the one called, or
  the argument itself can after a part of its value is in the parameter, as the right operand of `x - G(1, 2)` given
  to `G`, or the function calls itself, when it goes into a temporary; any other in the call's arguments block, into
  its parameter, in place when it reads that parameter, as `n - 1` given to `n`, unless what is worked out after it
  gives a variable it reads a value. A function calling itself gives its parameters their values in an order in which
  none is read once given its new one, an argument going through a temporary where no order is. Anything else,
  checked arithmetic, `/` and `%`, a value of another type, and the statements `switch`, `foreach`, `try` and
  `throw`, is a GN message at the line of what it is about: the first in a statement gives up the statement
  (`NotLoweredException`), the blocks of an `if` or a loop whose condition is given up still lowered for what they
  report, and nothing is dropped.
- `MessageLowerer` lowers a message given straight to `SendMessage` or `SendActionBar`, which is sent at once, as
  `spec/text.md` writes a component sent right away: the `ValueEvaluator` works the message out and finds, in the order
  C# works them out, the `int`s and `bool`s in it worked out when the datapack runs; the `ValueLowerer` works those out
  left to right (`LowerValues`) into registers holding them until the message is sent, an operand reading a variable
  which a later value changes copied first; and the evaluator works the message out again with a part reading each: a
  score part for an `int`, and for a `bool` a storage part reading its text, `True` or `False`, which the send puts into
  a place of `MessageTextPlaces` right before the message, every message's n-th bool sharing the n-th place, a key of
  its own in the compound `MessageText` at the storage's root, which setting a key makes when it is missing. The send
  names every register it reads, so that liveness keeps them and a call leading back between their working out and the
  send saves them in the frame. A value worked out into a constant after all is put in as its text.
- `CallGraph` holds the calls the lowered functions make, those in their blocks included, and the cycles among them,
  the strongly connected components Tarjan's algorithm finds: a call can lead back into its caller exactly when the
  function it calls is in the caller's component, and only such a call can change the caller's registers.
  `Liveness` is a backward analysis over a function's blocks: a call's arguments block runs before it, an `if` runs
  one of its blocks after its test, nothing is live after a `return`, a `break` goes on after its loop and a
  `continue` where its loop's round does. Each pass over the function reads, at the end of each loop's rounds, what
  the pass before found live at their start, from nothing, until no pass finds more, so that nesting costs a pass a
  level rather than passes of passes; the last pass gives the registers live after each statement and after each
  `if`'s and loop's test, and whether two are ever live together. `FrameInserter` then puts the frame statements in:
  around each call which can lead back, the caller's own registers live after it, but for the one its value goes
  into, are saved before the call, before its arguments block, and read back after it. Every block has frames of its
  own, pushed before its first such call which saves something and removed after its last, so that a base case
  returning first pushes none and a loop's body pushes and removes its frame each round; a `return`, `break` or
  `continue` which leaves a block between its push and its removal removes the frame first. A register keeps one key
  within a function, registers never live together may share one, and every function numbers its keys from the same
  first one; a register still holding the value kept under its key in the block's frame is not saved again.
- `FunctionWriter` writes a lowered function as its own `DatapackFunction` and the functions its branches and loops
  need, in the forms of `spec/control_flow.md`, every one working on the function's registers, a block written as one
  command run by `execute if` where it is one. A branch which never reaches its end is written as part of the code
  around it and run by `return run`; one which leaves on some paths returns 1 where it leaves, the returned value in
  its register, and is run by `execute if ... if function`, its caller returning `scoreboard players get` of the
  returned value, 1 when it is itself such a branch, or as a loop's round does. An `if` and `else` which is the last
  code, or after which nothing runs, is `execute if ... run return run <then>` and the else branch, and otherwise a
  function of its own in that form; an any-of condition is a line for each of its all-ofs. An `if` and `else` whose
  branches are one command each, both doing nothing but give one register a value, as `?:` into a register does, is
  instead the else branch's command, then the then branch's under each all-of, with no function, where neither the
  condition nor the then branch reads that register and no call is tested in the condition; it is written so where the
  statement would otherwise need a function: one of its own when code follows it, or one for its then branch as the
  last code of a function whose value is read. A then branch which only reaches its end, where the value of the
  function running it by `return run` is read, is a function of its own written as a branch's function run by `if
  function` is, so that it gives no value, an `if` and `else` ending it included. A condition testing a bool
  function's value right after the call, which nothing reads later, is `execute if|unless function`. A loop is a
  function its rounds run as: `while` and `for` test first with `execute unless ... run return 0`, `do` after the
  body, a `do` which cannot return and whose condition is one all-of calling its next round by `execute if ... run
  function`; the next round is called at the end of the body, by `return run function` when the body can return, a
  round's value then telling whether it returned, 1, or ended, 0, and the loop is started by `execute if function ...
  run` returning, and otherwise by `function`. `break` is `return 0` in the round and `continue` the step the end of
  the body runs, through a function of its own when that is more than one command. In a branch's function which leaves
  on some paths, `break` and `continue` return 1, a `continue` first starting the next round, and in a loop which can
  also return, each such branch's function puts into the outcome register whether it returned, which the round
  returns. The writer keeps what each block was written as, by how it was written, and writes each loop once, so that
  its work grows with the code nested rather than doubling with each level, and orders the functions it made by when
  they are first called.
- `CommandEmitter` writes the statements which run no code under a condition as commands: `scoreboard players
  set|add|remove|operation`, `tellraw` and `title` for messages, a message showing bools as their text first putting
  each into its place, `data modify storage <main> <place> set value "False"`, then `"True"` under `execute if score
  <bool> matches 1`, and a condition as `execute` clauses. `execute store success` puts a single test into a register;
  any other condition sets the register to 0, then to 1 under each of its all-ofs, as an `execute` stopped by a test
  before its last stores nothing. A call is its arguments block, then `function`, under `execute store result score`
  when its value goes into a register. A return giving the function's value is `return <value>` for a constant, and
  otherwise `return run` of the command before it when that command's result is the register's new value, a
  `scoreboard players` change or the call of a function returning a value, which makes a tail call, or else of
  `scoreboard players get`. The frame statements are `data modify storage <main> Stack append value {}`, `execute
  store result storage <main> Stack[-1].<key> int 1 run scoreboard players get`, `execute store result score ... run
  data get storage <main> Stack[-1].<key>`, and `data remove storage <main> Stack[-1]`.
- `ValueEvaluator` works out messages, and the values known when compiling which constants are not: text components,
  builders and colours the library's builtin text functions make (`PackFunction.Intrinsic`), and the component an
  interpolated string is made into, which holds each run of its text and each of its values as a part, with no text and
  no style of its own: a value of the type `TextComponent` as the component it is, and any other as the text its
  `ToString` gives, a conversion keeping the value, as one to `object`, looked through: a constant's, as an integer's
  digits, `True` or `False`, a char itself, a decimal as `TwoIntDecimal` writes it and an enum's value as the name of
  its constant, the first declared where several have it, or its digits where none has it; an interpolated string's, its
  parts' texts in turn; the full name of the type of a component, a builder or a colour known when compiling, as
  `Object.ToString` gives it; and nothing for a null. While a message is worked out, an `int` or a `bool` not known when
  compiling is put in by the part the `MessageLowerer` gives, and a string holding one is a `RunTimeTextValue`, the
  parts showing it, which is plain text where it is a component's text or is made one. A call is worked out receiver
  first, then its arguments in the order written. A message made of known values which no command can hold, a colour's
  amount out of range or a null where text is needed, has a GN message saying so, and so has a value it does not put in
  as its text, rather than the one for a message the compiler does not write.
- `DatapackWriter` names the functions through `DatapackNames`, the name providers of `spec/naming.md`, an admin
  function by its plain name in the `<namespace>_admin` module (`DatapackNames.GetAdminFunction`), and writes the
  files of `spec/runtime.md`, emptying a directory it wrote before, `kgvl-build.json` last, and refusing one it did
  not, and one which is or holds the project's or the library's directory, symbolic links followed one at a time as
  the system follows them (more than 40 on one path is taken for a loop, PJ 26). It names what the commands refer to
  as it writes them: each register a score of the fake player `#kgvl` in an objective of its own, the storage
  `<namespace>:main`, and each generated key of it a base-62 name, each keeping the name it is first given. It names
  no table, as it writes no number provider files. The build's identifier, which `Stopped` holds, is worked out from
  the files: they are made in memory with `DatapackSyntax.BUILD_ID_PLACEHOLDER` in each place of it, the identifier is
  the first 16 lowercase hexadecimal digits of the SHA-256 over all of them, in the ordinal order of their paths
  written with `/`, each its path in UTF-8, a 0 byte, its length as 8 bytes, least significant first, and its bytes,
  and the files are then made again with it and written. So the same code and compiler give the same identifier, and
  any change to a file another.

The model is not text: a `DatapackCommand` writes itself, naming what it refers to and the build's identifier through
an `IDatapackNameResolver`, only when the datapack is written, so that the model can be changed before then. The
resolver extends `IProviderNameResolver`, so that commands and the providers in them are named by one writer.
`DatapackUses` lists what a model's commands use, every register and every root of the main storage, each once, by
writing them through a resolver of its own which records what it is asked to name. Each command also says the most it
costs of the command quota as 26.3 counts it (`GetMostCost`), a call what its function costs and a macro line nothing
known, unless it is given the cost of the one kind of command it becomes, and `CommandQuotaBound` adds them up into
the most a call of a function can cost, none for a function which leads back into itself.


## Datapack pieces (`Datapack/`)

- `Pack/`, `Naming/`: the model of a datapack, and the name providers. A `DatapackFunction` is plain or a macro
  function, which every call gives its arguments and which alone may hold macro lines.
- `Commands/`: a class for each command, writing one line as 26.3's grammar reads it, the game's words in
  `CommandSyntax`: scoreboard objectives and scores, `execute` with its clauses, tests of scores, of functions and of
  the main storage, a place of it or a match of its root (`DataConditionClause`), and stores, and the command it runs,
  which is a model of its own, `return`, `function`, `data`, `gamerule`, `say` of text known when compiling, a text
  too long for one message cut into several, `schedule`, macro lines, `tellraw` and `title`. Each refuses what the
  game would not read as meant, such as adding a negative number, an `execute` ending with a store, or text which a
  function's file would not keep as written.
- `Storage/`: places in the main storage (`StoragePlace`, an NBT path from a key at its root), its keys (`StorageKey`,
  fixed, such as `Stack`, or generated), and NBT values known when compiling, compounds, lists, ints and strings, and
  the build's identifier (`NbtBuildId`), written as SNBT.
- `Text/`: text components known when compiling but for their parts read when the command sending them runs, a score
  part showing a register's score as its digits and a storage part showing the tag at a place of the main storage read
  as a component (`interpret:true`), and a part showing the build's identifier, which the resolver gives; colours;
  and `TextComponentWriter`, which writes a component as the SNBT the game's codec reads, naming what its run-time
  parts read through the command's `IDatapackNameResolver`, quoting and escaping strings as the game's own
  `StringTag.quoteAndEscape` does. `TextSyntax` holds the game's side of it, its
  colours' names included. Which of the library's `TextColor` properties is which colour is for `TextBindings` to say,
  so nothing here knows the library's members.
- `NumberProviders/`: a model of 26.3's number providers and predicates. It evaluates them with the game's exact
  semantics, and writes them as SNBT, or as JSON for a file, naming every datapack item through an
  `IProviderNameResolver`. Programs of `/compute` assignments and loops, and tables of constants, are made of them.
- `DecimalRuntime/`: `decimal`'s operations and functions as such programs, and the tables they read.
  `TwoIntDecimal`, in `Semantician/`, runs them to fold decimal constants, so the compiler and a datapack compute the
  same values. Every program keeps four rules: it is made only of the model's nodes; no command fails and no predicate
  swallows an error, on any operand, and running a program throws when one does; floats only estimate, while exact integer
  arithmetic decides every result; and rounding is half away from zero, with no negative zero. `TwoIntDecimal`'s
  parsing and printing, which only turn literals into constants and back, are plain C#.


## Command line and messages

`Main/Commandline/` is a small framework for flags, options and positional arguments, each with a parser for its
value. An empty value, as in `--description=`, is a value, which the option's parser takes or reports. The compiler's
arguments are registered in `CompilerArguments` and read into `CompilerOptions`, and `--help` is generated from them.
Each project setting (`Main/Project/ProjectSetting`) has an argument named after its key; `ProjectSettingsReader` reads
`kgvl-project.json` with `Utf8JsonReader`, comments allowed, lets the arguments override it, and checks every value, a
mistake being a PJ message naming the file, at the value's line, or the argument that gave it. Any mistake in the
settings stops the compilation before the code is read.

Every message is defined in `Error/ErrorRepository.cs`, in a category of `CompilerMessageCategory` with a number of its
own, warnings numbered apart. A stage's messages go into one `CompilerMessageCollection`, which merges a message equal
to the one just before it, and are printed at the end of the stage. Parse messages have a line and a column; the later
stages' messages have a line only.


## Known differences from C#

- Not parsed: an event's `add` and `remove` accessors, a lambda parameter's default value, named and `ref`
  arguments in `: base(...)`, `: this(...)` and a record's base list, an unbound generic type such as
  `typeof(List<>)`, a `default:` label in a section with `case` labels, a local declared in an argument, as in
  `TryGet(out int value)`, and a call of a function named inside `checked` or `unchecked`, as in `checked(F)(1)`.
- Accepted: a keyword as a local's name, such as `int static = 1;`.
- Not given: C#'s CS0435 to CS0437, for a namespace and a type of one name on the two sides of the library's boundary,
  though the name finds what C# finds.
- Declaration rules not checked: `notnull` constraints, constructor chains which loop (CS0516, CS0768), and what a
  record's copy constructor runs first (CS8868) and its access (CS8878).
- Two base lists which each need what the other's type inherits give fewer errors than Roslyn, which ones depending on
  the order of declarations, and the code is rejected either way. Thousands of classes each deriving from the next,
  declared from the far end, are slow: 3,000 take about 36 seconds.
- A parameter's default value written as `?:` with no type of its own, as in `int? a = true ? 1 : null`, is the
  value it chooses, which a call leaving the argument out is given, where code Roslyn compiles is given null.
- `MinValue % -1` of `int` and `long` in a constant outside `unchecked` is an error (EX 89), its quotient
  overflowing, as the C# standard defines the remainder; Roslyn folds it to 0.
- In bodies, in code rejected either way: a loop of more than 100 constants is RS 67 rather than C#'s CS0110, type
  arguments on a generic parameter (`T<int> x;`) are RS 2 where C# gives CS0307, a nested type called through a value
  is reported as a type reached through a value where C# gives CS1955, and a second, independent mistake in one
  statement is sometimes not reported.
