# KGVL — the language, and its target

## Shape of the language

KGVL is close enough to C# that a C# developer should read it without a manual.
The authoritative list of what the language currently recognises is
[`KeigValCompiler/KGVL.cs`](../KeigValCompiler/KGVL.cs); `tests/test.kgvl` is
the worked example.

Familiar from C#: namespaces and `using`; `class`, `struct`, `interface`,
`record`, `enum`, `delegate`, `event`; generics with `where` constraints;
properties and indexers; access modifiers and `static` / `abstract` / `virtual`
/ `override` / `sealed` / `readonly` / `required` / `const` / `new`; blocks and
`if` / `for` / `foreach` /
`while` / `do` / `switch` / `try` / `catch` / `finally` / `throw` / `return`;
throw expressions such as `x ?? throw new E()`, where C# allows them; `is` and
`as` with a type; `ref` / `out` / `in` / `params`, and default parameter values;
string interpolation; `nameof` / `typeof`.

Divergences from C# worth knowing:

- **`byte` is signed, `ubyte` is unsigned.** KGVL's integer keywords are
  `byte`/`ubyte`, `short`/`ushort`, `int`/`uint`, `long`/`ulong`. Do not assume
  C#'s `sbyte`/`byte` pairing.
- **Extra modifiers** exist that C# lacks: `builtin` and `inline` (both parsed
  today, as `PackMemberModifiers.BuiltIn` and `.Inline`). `builtin` is only
  for the standard library's own files — see
  [Built-in types and the standard library](#built-in-types-and-the-standard-library).
  `inline` forces a function's code to be inlined wherever it is called. It can
  help optimisation, especially where the compiler can simplify the inlined code
  for the arguments at a particular call site, at the cost of datapack size and
  duplicated commands. It is accepted on every kind of function: methods,
  constructors, operators and accessors (decided 2026-09-29). Nothing acts on it
  yet, since the backend does not exist.
- **Access modifiers** are C#'s, `internal` included (added 2026-09-29), with
  the same defaults. The two "assemblies" `internal` separates are the standard
  library and the code being compiled, so the library can keep helpers from
  user code; later, user-made libraries or runtime datapacks could be more.
  What a namespace holds, types and KGVL's own fields, properties, functions and
  events alike, can only be `public` or `internal`, as C#'s top-level types can.
  `protected internal` and `private protected` mean what they do in C#.
- **`params`** marks a variadic final parameter, alongside `ref`, `out` and `in`.
  As in C# before version 13, its type is an array, as in `params int[] values`
  or, the same type spelled out, `params Array<int> values`, and a call giving
  it no arguments passes an empty array, never null (decided 2026-09-30).
- **`raw` and `constalloc`** keywords.
`raw` currently does nothing, but the intended idea is to allow running "raw"
minecraft commands in the code. As of now, this isn't implemented.
`constalloc` is an optimization modifier that makes something (not yet decided if
function or field, or class, or what specifically) be compiled into code where
collection members and loop iterations are hardcoded into the mcfunction file itself.
This drastically increases the size of the output function, but can also massively optimize
the code if the "normal" code is expensive.
- **Arrays are jagged and nullable at every level.** A type of array depth N has
  N + 1 independently nullable positions, so `int?[]?[]?` is a nullable array of
  nullable arrays of nullable ints. The reading rule is that each `[]` wraps
  everything to its left in one more array, and a `?` always annotates whatever
  stands immediately to its left — so the leftmost `[]` is the *innermost*
  array. This differs from C#, where the leftmost rank specifier is the
  outermost; the KGVL rule was chosen because it makes every `?` position
  unambiguous. `TypeTargetIdentifier.NullabilityByLevel` stores these innermost
  first. True multidimensional arrays (`int[,]`) are not parsed.
- Namespaces are file-scoped and *reassignable mid-file* — a `.kgvl` file may
  contain several `namespace X;` statements, each switching the active namespace
  for what follows.
- Namespaces may contain members such as fields, properties and functions.
When imported or active, these members can be used in expressions. For example, if
a namespace that's been imported has a field `XYZ` and a function `Foo`, then a function in any member in
this file can do 
```
{
    int a = XYZ;
    XYZ++;
    if (XYZ > 5) { ... }
    Foo();
    // etc.
}
```
- **Code nested more than 512 levels deep is an error** (SF 5), rather than a
  stack overflow, and the rest of its file is not read (decided 2026-11-27).
  Every type, member, statement and value written inside another is one level
  deeper, and so is each link of a chain, such as each `.Next` of
  `a.Next.Next`, each `+ x` of `a + x + x`, each `else if`, each `[]` of an
  array type and each name of `A.B.C`. So a nested call costs two levels, its
  link and its argument. Ordinary code stays far below the limit.