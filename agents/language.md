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
- **No binary floating point.** There is no `float` or `double`. `decimal` is
  the only fractional type, and it is a *base-10* floating-point number — see
  below.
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
  Whether such a member may, must, or must not be written `static` is not
  decided; see the open questions. The compiler accepts it either way for now.
- `using A;` imports what namespace `A` holds, as in C# (decided 2026-09-29):
  its types and every member it holds, fields, properties, functions and events,
  since a KGVL namespace holds those too. It does **not** import the namespaces
  nested in `A`, so after `using A;`, `B.C` does not find `A.B.C`: reaching it
  takes `using A.B;` and then `C`, or the full name `A.B.C`. There is no
  `global::` (decided 2026-09-29).
- A type can be named in full, with the namespaces and types holding it, as in
  `KGVL.Collections.Generic.IEnumerable<int>`, anywhere a type is written, and
  a type before a `.` can have type arguments of its own, as in C#'s
  `Outer<int>.Inner` (decided 2026-09-30). As in C#, the first name is looked
  up from the innermost namespace outwards, and at each a namespace of that
  name is found before a type. Where both are declared there, the user's code
  finds its own, as Roslyn prefers what a compilation declares to what it
  imports: a namespace of its own hides a library type, and a type of its own
  a library namespace. The standard library, compiled as though on its own,
  never sees the user's namespaces. As in C#, a keyword such as `this`, `int`
  or `string` never stands before a `.` in a type's name. A type's nested types
  are inherited as in C#, by a class from its base classes and by an interface
  from its base interfaces, and a type's own base list and constraints see
  none of its members. Unlike C#, a namespace and a type of the same name on
  one side of the library's boundary clash even when the type is generic, as
  `Clash` and `Clash<T>` (decided 2026-10-01). Base lists which need each
  other resolved more than 100 deep, each naming a type the next one
  inherits, are an error rather than a stack overflow (decided 2026-10-01);
  no real program comes near it.
- **Code nested more than 512 levels deep is an error** (SF 5), rather than a
  stack overflow, and the rest of its file is not read (decided 2026-11-27).
  Every type, member, statement and value written inside another is one level
  deeper, and so is each link of a chain, such as each `.Next` of
  `a.Next.Next`, each `+ x` of `a + x + x`, each `else if`, each `[]` of an
  array type and each name of `A.B.C`. So a nested call costs two levels, its
  link and its argument. Ordinary code stays far below the limit.

## Member syntax

These five constructs were undefined until 2026-09-20 and are now **identical to
C#**, with the keywords `new`, `get`, `set`, `init`, `operator`, `implicit`,
`explicit` and `sealed` added to `KGVL.cs` to support them:

```
new Thing(1)                      new Thing { Field = 1 }
new int[5]        new int[2][]    new int[] { 1, 2 }      new[] { 1, 2 }

public Thing(int a) { }           public Thing(int a, int b) : this(a) { }

public int Count { get; set; }    public int Total { get => _total; }
public int Once { get; init; }    public int Quick => _total * 2;
public int Narrow { get; private set; }

public int this[int index] { get => _items[index]; set => _items[index] = value; }

public static Vec operator +(Vec a, Vec b) { }
public static implicit operator int(Vec v) => v._value;
```

An indexer, like a property, may be written with only a `=>` getter, and may have
`init` in place of `set`.

A field declaration declares one field. C#'s `public int a = 1, b = 2;` does not
parse, and is left so for now (owner, 2026-10-01); locals may still be declared
several together.

The overloadable operators are C#'s, fixed by `OverloadableOperator`: unary
`+ - ! ~ ++ --`, binary `+ - * / % & | ^ << >> >>>`, `== != > < >= <=`, and
implicit/explicit conversions. Whether a `+` or `-` is unary or binary is decided
by how many parameters it declares. C#'s `operator true` and `operator false` are
left out: they exist only so that `&&` and `||` can work on custom types, and
would bring many rules for little use. The rules for declaring them are also C#'s,
to be checked by the resolver: an operator is `public static`, takes a parameter
of the type declaring it, and `==`/`!=`, `<`/`>` and `<=`/`>=` are declared in
pairs. User code can overload all of them. Interfaces may declare operators too,
which with `static abstract` is how the standard library's generic maths
interfaces are written.

A constructor is recognised as a member with no return type whose name matches
the type holding it, so it needs no keyword of its own. `PackConstructor`
derives from `PackFunction` and carries the `this`/`base` chain.

**Explicit interface implementation** is C#'s: a member names the interface whose
member it implements before its own name, and is then reached only through that
interface. It is what lets `Int32` have both `const int MaxValue` and the static
`MaxValue` property that `IMinMaxValue<int>` asks for.

```
static int IMinMaxValue<int>.MaxValue => MaxValue;
IEnumerator<int> IEnumerable<int>.GetEnumerator() { ... }
int IList<int>.this[int index] { get => ...; }
static T IAdd<T>.operator +(T left, T right) => ...;
static explicit IConvert<T>.operator int(T value) => ...;
```

Functions, operators, properties and indexers can do this; the parser reports a
field which tries. The parser stores the interface on the member
(`IExplicitInterfaceMember.ExplicitInterface`) and checks nothing else: C#'s
rules, such as no access modifier on such a member, are the resolver's.

**Records** get a property from each positional parameter, as in C# (decided
2026-09-29): `record Point(int X, int Y)` has public `X` and `Y` properties with
`get` and `init`, each starting with its parameter's value. A positional record
passes its base record's constructor arguments in its base list, as in
`record Point3(int X, int Y, int Z) : Point(X, Y)`, which only the first entry
can take and only a record with a parameter list can give; its primary
constructor keeps them as a `base` chain. A record declaring a property or
field of that name keeps the value there instead, and so does one inheriting a
member of that name declaring no generic parameters, unless it is an abstract
property, which the made property overrides. What keeps it has to be an
instance field, or an instance property declaring a `get` of any access, of the
parameter's type, as C# checks it, and an inherited one cannot be hidden by a
member of the record's own. Positional parameters cannot be `ref` or `out`.
`RecordPropertyResolver` makes the properties. As in C#, every other constructor a
positional record declares has to run another first with `: this(...)`, so that
each leads to the primary one, except its copy constructor, `R(R original)`,
which takes the record by value, and a static constructor (decided 2026-09-30).
Only that `: this(...)` is written is checked yet, not where the chain ends.
Nothing else of C#'s records exists yet: no `Equals`, `ToString`, `Deconstruct`
or `with`.

**Record structures** are C#'s record structs (owner, 2026-11-27):
`record struct Point(int X, int Y)`, and `readonly record struct`. `record
class` is the long form of `record`. A record structure's positional
parameters become public properties with `get` and `set`, or `get` and `init`
in a readonly one, by the same rules as a record class's. It may list only
interfaces, so it passes no base arguments. Every constructor it declares but
a static one runs another first with `: this(...)`: a record structure has no
copy constructor, its values being copied anyway, so one taking the structure
by value has to as well. As for record classes, nothing else of C#'s exists
yet.

**Hiding** is C#'s, `new` modifier included (added 2026-09-29): a member with the
name of an inherited one hides it, and is to be written `new` to say that is
meant. As in C#, hiding without `new` is a warning, and so is `new` hiding
nothing, while a class's member hiding an abstract one is an error. All three
are the resolver's (`OverrideChecker`).

## Generic calls and the `<` ambiguity

`Foo<int>(x)` and `a < b > (c)` are the same run of characters, so `<` alone
decides nothing. KGVL uses C#'s rule: after a name, the type arguments are read
speculatively and kept **only when a `(` follows the closing `>`**. Everything
else rewinds and stays a pair of comparisons.

Two tokens may follow: `(` for a generic call, and `.` for a static member of a
closed generic type.

```
Foo<int>(x)        call, one type argument
obj.Method<int>(x) call on a member
Cache<int>.Value   static member of a closed generic type
Result<int>.Ok(5)  static factory on a closed generic type
a < b > c          two comparisons -- nothing usable follows '>'
a < 5 > (c)        two comparisons -- 5 cannot start a type name
a < b > (c)        CLAIMED AS A CALL, the one wrong case
(a < b) > (c)      comparisons again, which is how to force it
```

Only `(` is genuinely ambiguous: a real comparison can be written `a < b > (c)`,
and bracketing either side takes it back. `.` costs nothing: followed by a name
it cannot start a value, and followed by a digit it is a number such as `.5`,
which leaves `a < b > .5` a pair of comparisons, as in C#.

Static members are worth the syntax because a static member of a generic type
belongs to **one instantiation**: `Cache<int>.Value` and `Cache<string>.Value`
are different storage. The backend has to monomorphise generics anyway, since
the target has no runtime type system, so this costs it nothing extra.

## Casts and the `(` ambiguity

`(x)-y` could be a cast of `-y` or a subtraction, and KGVL decides as C# does.
What stands in the brackets can only be a type if it is a type keyword such as
`int`, or ends in the `>` of type arguments, the `]` of an array or the `?` of a
nullable marker; then it is a cast whatever value follows. A bare name could as
well be a value, so it is a cast only if what follows cannot continue an
expression: a name, a literal, `(`, `!` or `~`, but not the words `is`, `as` and
`switch`, and not `!=`.

```
(int)-x            cast -- int is only ever a type
(int?)-x           cast -- so is anything ending in '?', ']' or '>'
(x)-y              subtraction -- x could be a value
(x)(-y)            cast, which is how to force it for a bare name
(x)y               cast -- a name cannot continue an expression
(x) is T           a test of x, not a cast of a value named "is"
```

## Numeric literals

Number literals follow C#. A decimal is `1.5`, `.5`, `1.5e-3` or `5m`; an integer
is decimal, hexadecimal (`0xFF`) or binary (`0b1010`), optionally suffixed `u`,
`l` or both. Digit separators stand between digits (`1_000_000`, `1_000.5`) and
may also follow a prefix (`0x_FF`). A point not followed by a digit is member
access, so `3.ToString()` and `3.4.ToString()` call a method on the number.

An integer literal's type is the first of `int`, `uint`, `long` and `ulong` that
holds its value, narrowed to the unsigned ones by `u` and to the long ones by
`l`. Hexadecimal and binary are no exception: `0xFFFFFFFF` is a `uint`.

**Out-of-range literals are compile errors.** A decimal is checked as it is
parsed, since its range does not depend on where it is used: one above
`MaxValue`, or a nonzero one closer to zero than `Epsilon`, is an error. So is an
integer too large even for `ulong`. Whether an integer fits the type it is
assigned to, as in `byte b = 300`, depends on that type, so it is checked where
the value is converted to it, as in C#: a constant `int` converts implicitly to
a smaller integer type, `uint` or `ulong`, and a constant `long` to `ulong`, only
when its value fits.

**Escape sequences** in char and string literals are C#'s: `\0 \a \b \e \f \n \r
\t \v \' \" \\`, `\x` with one to four hexadecimal digits, `\u` with exactly
four, and `\U` with exactly eight, naming a code point up to U+10FFFF. As in C#,
`\x` takes as many hex digits as follow, up to four, so `"\x41BC"` is one char,
and a `\U` code point above U+FFFF is a surrogate pair, two chars, in a string,
and an error in a char literal, which holds one.

## Function bodies

Decided on 2026-10-01: what resolving function bodies (step 5.3) has to do.
Its first step is built: names, implicit conversions, locals, blocks,
assignments and `return`. The rest is not; see
[`architecture.md`](architecture.md). Everything not listed follows C#:
overload resolution, conversions, operators, `init` and `required`, protected
access, events, iterators, what may be thrown and caught.

- **Names in a body** are looked for in this order: locals and parameters, from
  the innermost block outwards; the function's generic parameters; the generic
  parameters and members of each type around the code, inherited members
  included, from the innermost type outwards; then at the
  current namespace and each one containing it, the fields, properties,
  functions and events it holds together with its types and namespaces; last
  the members and types of the namespaces imported with `using`, where two
  imports offering the name are ambiguous.
- **Lambdas** follow C#, capturing locals included; the backend moves captured
  locals into a compiler-made object, as C# does. The library declares
  `Action` and `Func` with 0 to 8 parameters, so that lambdas need no delegate
  of their own.
- **Generic type inference** is C#'s, including inference from a lambda's
  return type and from method groups.
- **`foreach`** takes C#'s pattern: a type with an accessible `GetEnumerator()`
  whose result has `MoveNext()` and `Current`, with arrays handled apart.
- **Constants** are computed as C# computes them, decimals with
  `TwoIntDecimal`, and as in C# a constant expression which overflows, a
  constant integer division by zero, and a constant conversion which does not
  fit are errors; there is no `unchecked` to allow them. Runtime arithmetic
  still wraps. Confirmed by the owner on 2026-10-01, casts included, so
  `(byte)300` is an error: a constant out of its target type's range is
  always one, and there is neither `checked` nor `unchecked` for now.
  **Decimal constants are the exception** (owner, 2026-11-27): they are
  folded exactly as the runtime computes them, so dividing by zero gives an
  infinity or NaN, overflow an infinity and underflow zero, with no error,
  where C# reports CS0020 and CS0463. The library's `decimal.NaN` and
  infinities are constants written that way, as `0m / 0m` and `1m / 0m`.
- **Flow analysis** is C#'s: a local read before it is surely assigned, an
  `out` parameter left unassigned, a path which does not return a value, and a
  `switch` section falling through are errors, and unreachable code is a
  warning. So are, as in C#, a local declared and never used, one assigned and
  never read, and a private field never used or never read.
- **Nullability** gives C#'s nullable warnings, as a step of its own after
  bodies resolve. Unlike C#, which needs attributes for it, it should look into
  the functions a body calls to see which nullable fields and parameters they
  assign, so that, for instance, a field set by an `Init()` just called is not
  warned about.
- **`typeof`** gives a minimal library type, `KGVL.Type`, enough for the
  compiler to compare types and print them. How a type exists at runtime is
  left to the backend, which will see how it is used: where it is known it can
  be written into the commands, and an object of unknown origin may carry an
  NBT entry naming its type, looked up in a table of type information.

Also decided on 2026-10-01, while building the first step:

- **No array covariance.** C# lets `string[]` convert to `object[]`, checked
  at runtime on every store into such an array. KGVL's `T[]` is `Array<T>`, a
  generic class, and has no such conversion: an array converts to `object` and
  to the interfaces `Array<T>` implements. Generic variance (`out T`), which
  would give the safe part of it, does not exist either; it could come later as
  a feature of its own.
- **Blocks** can be written as statements of their own, as in C#, and keep
  their locals to themselves. A `switch` section's statements go on to the next
  `case` or `default` label, as in C#, so a section may hold a block, or end
  with `continue` or with statements after its `break`.
- **Messages** about bodies are in the categories of their subject: values in
  Expression (EX), statements and locals in Statement (ST), and what a function
  returns in Function (FN), as the resolver's checks of parameters already are.
- A function returning nothing written with `=>`, as a constructor or a setter
  can be, runs its value, as in C#, which has to be one that can stand as a
  statement.
- **Bodies are checked even when declarations have errors** (confirmed by the
  owner). The C# compiler stops after reporting errors in declarations and
  checks no body; KGVL goes on, so that one run reports both. What an error leaves unknown, such as the type
  of a field whose type was not found, is treated as an error type, about which
  nothing more is reported.

## Built-in types and the standard library

Decided on 2026-09-28. The resolver loads the library, binds its builtin
members to what the compiler implements, and checks declarations. In function
bodies, implicit conversions and boxing are enforced; casts and operators are
not yet; see [`architecture.md`](architecture.md).

**Where it lives.** The built-in types and the standard library are ordinary
`.kgvl` files under [`library-stubs/`](../library-stubs/), laid out like .NET's:
a directory per namespace and a file per type, named after it. The compiler
parses them before the user's code, and only they may use `builtin`. User code
may still declare its own types in the `KGVL` namespace, under the normal rules.

**`builtin`.** On a member it means the compiler supplies the body, so the
member is written with `;` in place of one. On a type it means the compiler
decides how its values are stored, so the type declares no instance fields.
Everything else in a library file is ordinary KGVL, and should be: `Clamp`
written on top of builtin `<` and `>` is readable by users, so only operations
which need hand-written commands are builtin. Types such as `decimal` are
builtin so that the compiler can recognise and optimise them.

**Keyword aliases.**

| Keyword | Type | Keyword | Type |
|---|---|---|---|
| `byte` | `KGVL.Int8` | `ubyte` | `KGVL.UInt8` |
| `short` | `KGVL.Int16` | `ushort` | `KGVL.UInt16` |
| `int` | `KGVL.Int32` | `uint` | `KGVL.UInt32` |
| `long` | `KGVL.Int64` | `ulong` | `KGVL.UInt64` |
| `decimal` | `KGVL.Decimal` | `char` | `KGVL.Char` |
| `bool` | `KGVL.Boolean` | `string` | `KGVL.String` |
| `object` | `KGVL.Object` | | |

`T?` on a value type is `KGVL.Nullable<T>`; on a reference type it is only an
annotation, as in C#. `T[]` is `KGVL.Array<T>`, a generic class unlike C#'s
`System.Array`, since without a runtime type system a generic one is simpler.

The annotation is kept, not thrown away (decided 2026-09-29): the owner wants the
compiler to be able to check nullability, which helps debugging. It plays no part
in whether two types are the same, as in C#, so `Foo(string)` and `Foo(string?)`
are the same signature and cannot both be declared, and an override or an
interface implementation may differ from what it overrides in annotations only.
How strict nullability checking in function bodies should be is to be decided
with them.

**`object` and boxing.** Every type derives from `KGVL.Object`, which declares
`ToString`, `Equals` and `GetHashCode`. Structs and enums are boxed when
converted to `object` or to an interface type, as in C#. Generic code does not
box: generics are monomorphised, so a call through a constraint on `T` goes
straight to the member of the type argument. How a box, or any value, is stored
is chosen by the compiler case by case. Structs are generally scoreboards or
storage NBT; classes may also use entities, items and other game state.

**Integers behave like C#'s**, unless that would cost hundreds of commands per
operation:

- `+ - *`, `++ --`, unary `-` and narrowing conversions wrap to the type's width.
- `/` and `%` truncate towards zero. Scoreboards floor, so negative operands
  need a correction.
- Dividing by zero throws `DivideByZeroException`.
- A shift count is masked to the type's width, so `x << 33` is `x << 1` for an
  `int`.

Scoreboards have no bitwise operations, so `&`, `|`, `^` and bit counting are
the likeliest to reach that cost, along with 64-bit `/` and `%`. Their meaning
stays C#'s; making them cheap, for instance special-casing `x & 0xFF`, is the
backend's problem.

**`char`** is a 16-bit UTF-16 code unit, as in C# and in Java, whose strings
Minecraft's are. In a datapack a `char` is obtained by indexing a string.

**Conversions between primitives** are declared in the library as `implicit`
and `explicit` operators on the source type, not built into the language. One is
implicit only when it cannot lose information. `decimal` holds 9 digits, so
`int`, `uint`, `long` and `ulong` convert to it explicitly:

```
from \ to  Int8 UInt8 Int16 UInt16 Int32 UInt32 Int64 UInt64 Char Decimal
Int8        -    E     I     E      I     E      I     E      E    I
UInt8       E    -     I     I      I     I      I     I      E    I
Int16       E    E     -     E      I     E      I     E      E    I
UInt16      E    E     E     -      I     I      I     I      E    I
Int32       E    E     E     E      -     E      I     E      E    E
UInt32      E    E     E     E      E     -      I     I      E    E
Int64       E    E     E     E      E     E      -     E      E    E
UInt64      E    E     E     E      E     E      E     -      E    E
Char        E    E     E     I      I     I      I     I      -    I
Decimal     E    E     E     E      E     E      E     E      E    -
```

Boxing and unboxing are the exception: they are rules of the language, as in C#,
and are declared nowhere.

Two rules make up for `int` not converting to `decimal` implicitly, both the
owner's on 2026-11-27, and both KGVL's own, since C# needs neither:

- **A constant of an integer type converts implicitly to `decimal` when the
  decimal holds its value exactly**, within its 9 digits, as a constant `int`
  converts implicitly to a smaller integer type when its value fits. So
  `decimal price = 5;` and `price * 2` need no cast, while
  `(decimal)1234567891` does, and so does a variable of type `int`.
- **Choosing between operators or overloads, an integer type is a better
  conversion target than `decimal`.** C# prefers `int + int` for `byte + byte`
  because `int` converts implicitly to `decimal`; without that, both `int +
  int` and `decimal + decimal` would apply equally, and every operator on the
  8 and 16 bit integers and `char` would be ambiguous. With it, `byte + byte`
  is `int + int`, as in C#, and `F(int)` is chosen over `F(decimal)` for a
  `byte`.

With no binary floating point, and `long` and `ulong` reaching `decimal` only by
a cast, some operators C# has find none in KGVL: `long + ulong` and `int + ulong`
are errors, where C# picks among float, double and decimal and reports them
ambiguous; and `decimal + int` of a variable needs a cast, as `price * 2` of a
constant does not.

**`const`** follows C#: on fields and locals, with a value fixed at compile time
of a primitive, string or enum type, and implicitly static. The value is
required, and a `const` without one is a parse error. Constant strings joined
with `+` or compared are constants, as in C#. String's `+` and `!=` are written in
KGVL by the library, but the compiler knows them as C#'s predefined operators, so
they are found as C# finds its own, as `object + null` shows: it joins, as in C#,
though neither operand is a string.

**Static abstract and static virtual interface members** follow C#, including
operators declared in interfaces, so the library can offer C#'s generic maths
interfaces (`INumber<TSelf>` and the rest). Because generics are monomorphised,
a call through one becomes a direct call for each instantiation, with no
dispatch at runtime.

## `TwoIntDecimal`

Minecraft scoreboards hold **32-bit signed integers and nothing else** — there
is no hardware float. `decimal` is therefore a **software floating-point number
in base 10**, built from two ints, in
[`TwoIntDecimal.cs`](../KeigValCompiler/Semantician/TwoIntDecimal.cs), with the
mathematical functions over it in
[`TwoIntDecimalMath.cs`](../KeigValCompiler/Semantician/TwoIntDecimalMath.cs).

It is a float, not fixed-point: the exponent is stored, not implied.

| Field | Meaning |
|---|---|
| `Mantissa` (`int`) | 9 significant **decimal** digits, normalised to a magnitude in `[100_000_000, 999_999_999]`. Carries the sign. |
| `Exponent` (`int`) | Base-10 exponent, restricted to `[-999_999_999, 999_999_999]`. |

```
value = Mantissa × 10^(Exponent − 8)
```

Because the radix is 10 rather than 2, values like `0.1` are exact, which binary
IEEE-754 cannot do. It is the same family as C#'s `decimal` (also base-10
floating point) but much narrower — 9 digits against C#'s 28–29 — and unlike
C#'s `decimal` it carries the full set of IEEE-style special values:

- `NaN` — encoded as `|Mantissa| > 999_999_999`
- `PositiveInfinity` / `NegativeInfinity` — encoded as `Exponent == int.MaxValue`
- `Epsilon`, `MaxValue`, `MinValue`, plus `Zero`, `One`, `Pi`, `E` and `Tau`
- division by zero yields ±Infinity rather than throwing; `0 / 0`, `∞ − ∞` and
  `∞ × 0` yield NaN

Nothing in the type throws. Overflow saturates to an infinity, underflow flushes
to zero, and every undefined operation is a NaN. Two deliberate departures from
IEEE-754: rounding is **half away from zero** rather than half to even, because
it costs one comparison in commands instead of three, and there is **no negative
zero**, because distinguishing it would need a field the two ints do not have.

Scientific notation (`1.5e10`) parses, and `ToString` round-trips through
`TryParse` for every representable value.

`TryParse` is also the **one parser for decimal literals** in KGVL source. The
source parser only finds where a literal ends and hands its text over, so the
grammar lives in one place, and a malformed literal is reported with the reason
`TryParse` gives. The one thing a literal may contain that a string parsed at
runtime may not, digit separators, is opted into through `DecimalParseOptions`.
Text naming a number out of range does not parse, and `Parse` throws
`OverflowException` for it; arithmetic is unaffected and still saturates to an
infinity or zero.

**Every operation of `TwoIntDecimal`, and `Sqrt`, `Cbrt`, `RootN`, `Pow`, `Exp10`,
`Exp` and the logarithms, is a decimal program**: a few commands, each one
expression tree of Java 26.3's number providers, which `/compute` evaluates at
once. The other functions which approximate are not programs yet; see below. The
programs are in
[`Datapack/DecimalRuntime/`](../KeigValCompiler/Datapack/DecimalRuntime/), written
in the provider model of
[`Datapack/NumberProviders/`](../KeigValCompiler/Datapack/NumberProviders/). The
compiler runs them with the game's exact semantics to fold constants, and the
backend will print them as commands, so the two cannot drift apart. Every
program follows four rules:

1. Only the model's nodes, in programs of assignments and loops. No C# arithmetic
   touches a value the program will see.
2. No command fails and no predicate swallows an error, on any operand, special
   values included, since in game a failing command stores 0. The compiler throws
   for a program that breaks this.
3. Floats only estimate, and exact integer arithmetic decides: no result of an
   exact or correctly rounded operation depends on how a float rounds. A function
   which approximates may also work out in float the terms far below its last
   digit, within the error measured for it.
4. Rounding is half away from zero, and there is no negative zero.

`TryParse`, `Parse`, `ToString` and the `double`/`float`/`long` conversions are
the exception, and are marked as such: they turn source literals into constants and
back, which happens in the compiler and never in a datapack. So are helpers such as
`IsNaN` and `Min`, whose library counterparts are written in KGVL.

Some programs look values up in **tables**, which a datapack holds as number
provider files, `data/<namespace>/context_int_provider/<path>.json` or
`context_float_provider`, each a balanced tree of conditionals over one index
score, so that a lookup costs a comparison for each halving of the table. Their
constants are written out in
[`DecimalTables`](../KeigValCompiler/Datapack/DecimalRuntime/DecimalTables.cs)
rather than worked out from `Math` when the compiler starts, whose last bit may
differ between machines, and the test project works every one out again to
sixty digits.

| Operation | Commands |
|---|---|
| `+`, `-`, `/` | 7 |
| `*` | 5 |
| `Sqrt` | 6 |
| `Cbrt` | 7 |
| `RootN` | 25 |
| `Pow` | 38 |
| `Exp10` | 10 |
| `Exp` | 14 |
| `Log10`, `Log`, `Log2` | 13, 12, 14 |
| `Log` with a base | 31 |
| comparisons, decimal to int | 1 |
| `Floor`, `Ceiling`, `Truncate`, `Round`, `Round(x, n)` | 3 |
| int to decimal | 4 |
| `%` | 11, plus 4 per six digits of exponent difference up to 120; beyond, 17 plus 10 per bit of it; 327 at most |

Of these only `%` loops. The library takes no iteration counts anywhere.

`TwoIntDecimal` holds the number and the operations which are exact or correctly
rounded: the four operators, `%`, comparison and the rounding family.
`TwoIntDecimalMath` holds `Sqrt`, also a correctly rounded program, `Cbrt`,
`RootN`, `Pow`, `Exp10`, `Exp` and the logarithms, programs within one unit in
the last place, and the other functions which approximate: the trigonometric and
hyperbolic functions. Those are not programs yet: they still run loops of
`TwoIntDecimal`'s operators, and take iteration counts internally, until each
family is rewritten to cost a fixed few commands and land within one unit in the
last place.

**Accuracy.** `+ - * /` and `Sqrt` are correctly rounded, half away from zero:
the exact result rounded once. `%`, the rounding family and decimal to int are
exact, and so is int to decimal, but for an int of ten digits, whose last digit
rounds half away from zero. `Cbrt` is within one unit in the last place and
exact for every cube, and correctly rounded but where the root lies within a few
millionths of halfway between two results, where about one value in two million
rounds the other way, none more than 0.500004 units off on 60,000,000 sampled
mantissas. `Exp10` and `Exp` are within one unit in the last place: each gives
one of the two nine-digit values either side of the exact one,
at most 0.69 units from it on 300,000 sampled powers each, and correctly rounded
in all but about 1.5% of them. `Exp10` of a whole power is exact. `Log10`, `Log`
and `Log2` are within one unit as well, at most 0.55, 0.58 and 0.63 units off on
300,000 sampled values each, and correctly rounded in all but 0.1 to 0.3% of them.
They are exact where the result has nine digits, as `Log10` of a power of ten and
`Log2` of a power of two are, and a result near zero keeps every digit. `Log`
with a base works both logarithms out to twelve digits before it divides, and is
at most 0.67 units off on 300,000 sampled pairs, correctly rounded in all but
0.17% of them and exact where the quotient has nine digits, as `Log(8, 2)` is; its
special values are what dividing the two logarithms gives. `RootN` is within one
unit, at most 0.69 units off on 300,000 sampled values and degrees, correctly
rounded in all but 1.3% of them, and exact where the root has nine digits. It
gives the degrees 2, 3 and -1 to `Sqrt`, `Cbrt` and `1 / x`, so that a root
agrees with those, which a program cannot do itself: the backend has to choose
the same way. `Pow` works `y log10|x|` out to about `3e-11` from a logarithm of
about twenty digits, so that it is within one unit wherever its result is
finite, at most 0.67 units off on 300,000 sampled pairs, correctly rounded in all
but 1% of them, and exact where its result has nine digits, as `2^10` and `4^0.5`
have. A whole power goes through it too, so `Pow(x, 2)` and `Pow(x, -1)` are
within one unit, where `x * x` and `1 / x` are correctly rounded. The functions
which are not programs yet do much worse than their old claim of 1 to 5 units in
the last place. Sampled against exact values, which gives a floor on the worst
case rather than a bound:

- `Sinh`, `Cosh` and `Tanh` lose digits to their own arithmetic, although `Exp`,
  which they go through, no longer does.
- `Sin`, `Tan`, `Asin`, `Atan`, `Acos` near 1 and `Cos` near its zeros carry an
  absolute error of a few `1e-9`, up to about `5e-8` in places. A result near
  zero loses its digits to it, and below about `1e-9` even its sign:
  `Sin(1e-12)` gives `-3.85e-10`, and `Acos(0.999999999)` is 41,000 units in the
  last place off.
- Trigonometry reduces its argument against a 9-digit `π/2`, losing about one
  digit per power of ten in `|x|`; past `1e9` it returns NaN rather than a number
  with no correct digits in it.

**`%` is exact**, as C#'s is, with the sign of the dividend. Two values are whole
numbers of the smaller one's unit, so their remainder always fits nine digits: it
is `(A × 10^d) mod B` of the mantissas, `d` being the difference of the exponents.
It takes six digits of `d` per step of long division up to a difference of 120,
and past that raises ten to the power `d` by squaring, so even the widest
difference, about two billion, costs 327 commands. `Pow` takes a negative base's
sign from the power's units digit.

`TwoIntDecimal` is a **specification of the runtime's arithmetic**, executable in
C# so it can be tested, not merely a convenience type for the compiler's own use.
Changing its behaviour changes the language's arithmetic semantics.

## The target, and why it constrains everything

The backend does not exist yet, so nothing here is settled. But these properties
of Minecraft datapacks will shape the language, and they are the reason this
project is hard:

- **Integers only.** All arithmetic lowers to scoreboard operations on 32-bit
  signed ints. 64-bit types and `decimal` must be synthesised from multiple
  scoreboard values.
- **No call stack.** `function` calls exist but there are no parameters, no
  return values, and no locals. A stack must be built by hand out of storage NBT
  and a stack-pointer scoreboard.
- **Hard recursion and iteration limits.** Function call depth and commands per
  tick are capped by server configuration. Unbounded recursion and long loops
  are not merely slow, they silently stop.
- **No heap.** Objects must be modelled as entries in storage NBT (or as marker
  entities) with hand-rolled allocation and identity.
- **No exceptions, no dynamic dispatch, no closures.** `try`/`catch`, `virtual`
  and lambdas all need to be lowered to explicit branching and dispatch tables.
- **Branching is `execute if`.** There is no jump. Control flow becomes a graph
  of `.mcfunction` files invoked conditionally.

These are known properties of the platform rather than measurements taken in
this project. Before the backend is designed, they should be **verified against
the current Minecraft Java Edition version** — command syntax, the storage NBT
API, and the relevant limits have all changed across versions, and the pack
format number the compiler emits will depend on the answer.

## Open design questions

The repository owner decides these. Agents should surface them, not settle them.

- Which Minecraft version and `pack_format` is the target?
- How are objects represented — storage NBT, marker entities, or parallel
  scoreboards? This decision cascades into almost everything else. Only the
  direction is decided: the compiler chooses per case, as described under
  [Built-in types and the standard library](#built-in-types-and-the-standard-library).
  The concrete schemes are open.
- Is garbage collected memory in scope, or is allocation arena/static only?
- What does `T?` mean for a type parameter which could be a value type or a
  reference type? In C# it is `T` itself for a value type and an annotation for a
  reference type. The library avoids it for now: `IEquatable<T>.Equals` takes
  `T`, not C#'s `T?`.
- Do `virtual` / interfaces survive to the backend, or does the compiler require
  whole-program devirtualisation?
- The standard library's shape is decided (see above), and `builtin` members are
  implemented in the compiler. Still open: whether `raw` is also a way to write
  some of them as commands inside the library itself.
- What is the interop story for reading and writing actual game state —
  entities, blocks, inventories?
- May the fields, properties, functions and events a namespace holds be written
  `static`, must they be, or must they not be? They belong to no object either
  way. C# has nothing to compare: its nearest relative, a `const`, is static
  already and may not say so. The compiler accepts both for now.

If a task requires an answer to one of these, **ask rather than picking one.**
An assumption baked into the front-end is expensive to remove later.
