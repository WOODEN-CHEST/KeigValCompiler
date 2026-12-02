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
string interpolation; `nameof` / `typeof`; `checked` and `unchecked`, as values,
`checked(a * b)`, and as blocks, `unchecked { ... }`.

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
  constructors, operators and accessors. Nothing acts on it.
- **Access modifiers** are C#'s, `internal` included, with
  the same defaults. The two "assemblies" `internal` separates are the standard
  library and the code being compiled, so the library can keep helpers from
  user code; later, user-made libraries or runtime datapacks could be more.
  What a namespace holds, types and KGVL's own fields, properties, functions and
  events alike, can only be `public` or `internal`, as C#'s top-level types can.
  `protected internal` and `private protected` mean what they do in C#.
- **`params`** marks a variadic final parameter, alongside `ref`, `out` and `in`.
  As in C# before version 13, its type is an array, as in `params int[] values`
  or, the same type spelled out, `params Array<int> values`, and a call giving
  it no arguments passes an empty array, never null.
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
  stack overflow, and the rest of its file is not read.
  Every type, member, statement and value written inside another is one level
  deeper, and so is each link of a chain, such as each `.Next` of
  `a.Next.Next`, each `+ x` of `a + x + x`, each `else if`, each `[]` of an
  array type and each name of `A.B.C`. So a nested call costs two levels, its
  link and its argument. Ordinary code stays far below the limit.


## Names and `using`

- `using A;` imports what namespace `A` holds: its types, and its fields,
  properties, functions and events. It does not import the namespaces inside
  `A`, so after `using A;`, `B.C` does not find `A.B.C`. There is no `global::`.
- A type can be named in full, with the namespaces and types holding it, as in
  `KGVL.Collections.Generic.IEnumerable<int>`, and a type before a `.` can have
  type arguments of its own, as in `Outer<int>.Inner`. As in C#, the first name
  is looked for from the innermost namespace outwards, and at each a namespace of
  the name is found before a type. Where both are declared there, the user's
  code finds its own, as Roslyn prefers what a compilation declares to what it
  imports. The standard library never sees the user's namespaces.
- Nested types are inherited as in C#, by a class from its base classes and by
  an interface from its base interfaces. A type's own base list and constraints
  see none of its members.
- Unlike C#, a namespace and a type of one name on one side of the library's
  boundary clash even when the type is generic, as `Clash` and `Clash<T>` do.
- Base lists which need each other resolved more than 100 deep are an error.


## Members

Constructors, properties, indexers, operators, conversions and explicit
interface implementations are written as in C#, and so are object creation and
its initializers:

```
new Thing(1)                      new Thing { Field = 1 }
new int[5]        new int[2][]    new int[] { 1, 2 }      new[] { 1, 2 }

public Thing(int a, int b) : this(a) { }

public int Count { get; set; }    public int Total { get => _total; }
public int Once { get; init; }    public int Quick => _total * 2;

public int this[int index] { get => _items[index]; set => _items[index] = value; }

public static Vec operator +(Vec a, Vec b) { }
public static implicit operator int(Vec v) => v._value;
static int IMinMaxValue<int>.MaxValue => MaxValue;
```

Where KGVL differs:
- A field declaration declares one field: `public int a = 1, b = 2;` does not
  parse. Locals may still be declared several together.
- The overloadable operators are C#'s without `operator true` and
  `operator false`, so `&&` and `||` work on `bool` alone, and the condition
  of an `if`, a loop or `?:` has to convert to `bool` implicitly.
- A constructor is a member with no return type, named like its type.

Records are C#'s positional records. `record Point(int X, int Y)` has public
`X` and `Y` properties with `get` and `init`, each starting with its parameter's
value, unless the record declares or inherits a member of that name to keep it
in, by C#'s rules. A record passes its base record's arguments in its base list,
as in `record Point3(int X, int Y, int Z) : Point(X, Y)`. Every other
constructor of a positional record runs another first with `: this(...)`,
except its copy constructor, `R(R original)`, and a static one. `record class`
is the long form of `record`. `record struct` and `readonly record struct` are
C#'s record structs: their properties have `get` and `set`, or `get` and `init`
when readonly, and they have no copy constructor. Records get none of the
members C# makes for them beyond these properties: no `Equals`, `ToString`,
`Deconstruct` or `with`.

Hiding is C#'s: a member named like an inherited one hides it and is written
`new`, with C#'s warnings when it is not, or is and hides nothing.


## Generic calls and the `<` ambiguity

`Foo<int>(x)` and `a < b > (c)` are the same characters. As in C#, after a name
in a value the type arguments are read speculatively and kept only when `(` or
`.` follows the closing `>`; otherwise they are comparisons. So `X<int>;` does
not parse, and is written `X<int>.Member`.

```
Foo<int>(x)        call, one type argument
Cache<int>.Value   static member of a closed generic type
a < b > c          two comparisons
a < 5 > (c)        two comparisons, since 5 cannot start a type
a < b > (c)        read as a call
(a < b) > (c)      comparisons, which is how to write them
```


## Casts and the `(` ambiguity

As in C#, brackets before a value are a cast when what stands in them can only
be a type: a type keyword such as `int`, or anything ending in the `>` of type
arguments, the `]` of an array or the `?` of a nullable. A bare name in
brackets is a cast only when what follows cannot continue an expression: a
name, a literal, `(`, `!` or `~`, but not `is`, `as`, `switch` or `!=`.

```
(int)-x            cast
(x)-y              subtraction, since x could be a value
(x)(-y)            cast, which is how to write it for a bare name
(x)y               cast
(x) is T           a test of x
```


## Literals

Number literals are C#'s. A decimal is `1.5`, `.5`, `1.5e-3` or `5m`; an
integer is decimal, hexadecimal (`0xFF`) or binary (`0b1010`), with an optional
`u`, `l` or both. Digit separators stand between digits and after a prefix, as
in `1_000_000` and `0x_FF`. A point not followed by a digit is member access, so
`3.ToString()` calls a method on the number.

An integer literal's type is the first of `int`, `uint`, `long` and `ulong`
that holds its value, narrowed by `u` and `l`, so `0xFFFFFFFF` is a `uint`. A
decimal literal outside `decimal`'s range, and an integer too large even for
`ulong`, are errors. Whether an integer constant fits the type it is converted
to is checked where it is converted, as in C#.

Escape sequences in char and string literals are C#'s: `\0 \a \b \e \f \n \r
\t \v \' \" \\`, `\x` with one to four hexadecimal digits, `\u` with four and
`\U` with eight, naming a code point up to U+10FFFF. A `\U` above U+FFFF is two
chars in a string, and an error in a char literal.


## Function bodies

Bodies follow C#, unless this section says otherwise.

- **Names** are looked for in this order: locals and parameters, from the
  innermost block outwards; the function's generic parameters; the generic
  parameters and members, inherited ones included, of each type around the
  code, from the innermost outwards; at the current namespace and each one
  holding it, the fields, properties, functions and events it holds, with its
  types and namespaces; last, what the `using` imports offer, where two
  offering the name are ambiguous.
- **Lambdas** are C#'s, captures included, and the library's `Action` and
  `Func` delegates serve them.
- **Generic type inference** is C#'s, inference from lambdas and method groups
  included.
- **`foreach`** takes C#'s pattern of `GetEnumerator`, `MoveNext` and
  `Current`, with arrays apart.
- **`checked` and `unchecked`** are C#'s: each decides whether the integer
  arithmetic written inside it throws `OverflowException` when a result does
  not fit, or wraps around, the innermost deciding, and not the code of the
  functions called there. Outside both, the project's `checked_arithmetic`
  setting decides for the project's code, and the standard library's code is
  unchecked ([`spec/integers.md`](../spec/integers.md)).
- **Constants** are worked out as C# works them out: an integer constant which
  overflows and a cast of a constant which does not fit are errors, whatever
  the project's setting, unless written inside `unchecked`, where they wrap
  around, keeping their low bits. A constant integer division by zero, a
  constant converted implicitly to a type it does not fit, and a decimal
  constant cast to an integer type it does not fit are errors everywhere.
  Unlike C#'s compiler, which folds it to 0, `MinValue % -1` of `int` and
  `long` overflows outside `unchecked`, as its quotient does, as the C#
  standard has it. Decimal constants are worked out as a datapack computes
  them, so `1m / 0m` is an infinity and `0m / 0m` NaN, with no error.
- **Flow analysis** is C#'s: reading a local before it is surely assigned,
  leaving an `out` parameter unassigned, a path which returns no value and a
  `switch` section falling through are errors, and unreachable code, unused
  locals and private fields never used or never read are warnings.
- **Nullable warnings** are C#'s, except that a call is looked into to see which
  nullable fields and `out` parameters it surely assigns, so that a field an
  `Init()` just set is not warned about.
- **`typeof`** gives the library's `KGVL.Type`, which can be compared and
  printed.
- **No array covariance**: `string[]` does not convert to `object[]`, only to
  `object` and the interfaces `Array<T>` implements.
- **Interpolated strings** converted to `TextComponent` are made into a
  component part by part ([`spec/text.md`](../spec/text.md)), as C# 10 converts
  one to an interpolated string handler, `TextComponent` being the one type
  with such a conversion: constant or not, interpolated strings joined by `+`
  as one, and, for one which is not a constant, chosen over a string by
  overload resolution. Their values are what a string takes.
- **Blocks** may be written as statements of their own, and keep their locals to
  themselves. A `switch` section's statements run on to the next label, as in C#.
- A function returning nothing written with `=>` runs its value, which has to be
  one that can stand as a statement.
- **Messages** about bodies are in the categories of their subject: values in
  EX, statements and locals in ST, and what a function returns in FN.


## Built-in types and the standard library

The standard library is KGVL source in [`library-stubs/`](../library-stubs/),
laid out like .NET's, a directory per namespace and a file per type named after
it, and only its files may use `builtin`. On a member, `builtin` means that the
compiler supplies the body, so the member ends with `;`. On a type, it means
that the compiler decides how its values are stored, so the type declares no
instance fields. Everything else in the library is ordinary KGVL, and should
be: only what needs commands written by hand is builtin. The primitive types
have only plain `Parse` and `ToString`; conversions to and from text with
options, such as a number base or a format, belong in a library class of their
own. User code may declare its own types in the `KGVL` namespace.

The library's names follow one set of rules:
- A type's name says what it is: `TextComponent`, not `Component`. An interface's
  name starts with `I`, as `IAudience` does.
- `Create` is a static function making a value of the type's usual kind, and
  `Create<Kind>` one making another kind, as `TextComponent.CreateTranslatable`
  does.
- `With<Thing>` returns a copy with one thing changed, and never changes the
  value it is called on.
- `Set<Thing>` and `Append` change a builder and return it, so that calls can be
  chained.
- `To<Type>` converts to another type, as `ToBuilder` and `ToString` do.
- `Parse` and `TryParse` read a value from text.
- A boolean's name starts with `Is` or `Has`, as `IsBold` and `HasValue` do.

| Keyword | Type | Keyword | Type |
|---|---|---|---|
| `byte` | `KGVL.Int8` | `ubyte` | `KGVL.UInt8` |
| `short` | `KGVL.Int16` | `ushort` | `KGVL.UInt16` |
| `int` | `KGVL.Int32` | `uint` | `KGVL.UInt32` |
| `long` | `KGVL.Int64` | `ulong` | `KGVL.UInt64` |
| `decimal` | `KGVL.Decimal` | `char` | `KGVL.Char` |
| `bool` | `KGVL.Boolean` | `string` | `KGVL.String` |
| `object` | `KGVL.Object` | | |

`T?` on a value type is `KGVL.Nullable<T>`. On a reference type it is an
annotation, kept for nullable warnings and no part of whether two types or two
signatures are the same, as in C#. `T[]` is `KGVL.Array<T>`, a generic class.

Every type derives from `KGVL.Object`, which declares `ToString`, `Equals` and
`GetHashCode`. Structs and enums are boxed when converted to `object` or to an
interface, as in C#. Generics are monomorphised, so generic code does not box,
and a call through a constraint on `T`, to a `static abstract` member too, goes
straight to the type argument's member. Static abstract and static virtual
interface members are C#'s, operators included.

Integers are C#'s, with the overflow rules and the compiled forms of
[`spec/integers.md`](../spec/integers.md). `char` is a UTF-16 code unit, as in
C# and in Java, whose strings Minecraft's are.

Conversions between the numeric types are the library's `implicit` and
`explicit` operators, declared on the type converted from, not rules of the
language; boxing and unboxing are the language's, as in C#. A conversion is
implicit only when no value is lost. `decimal` holds 9 digits, so `int`,
`uint`, `long` and `ulong` convert to it explicitly:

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

Two rules of KGVL's own make up for `int` not converting to `decimal`
implicitly:
- A constant of an integer type converts implicitly to `decimal` when `decimal`
  holds its value exactly, so `decimal price = 5;` and `price * 2` need no
  cast, while `(decimal)1234567891` does, as does a variable of type `int`.
- Choosing between operators or overloads, an integer type is a better
  conversion target than `decimal`, so `byte + byte` is `int + int`, as in C#,
  and `F(int)` is chosen over `F(decimal)` for a `byte`.

So `long + ulong` and `int + ulong` find no operator, where C# reports them
ambiguous, unless both values are constants which `decimal` holds exactly,
which are then worked out as decimals: `-1 + 5ul` is the `decimal` 4. Nor does
`-` of a `ulong?`, which C# also reports ambiguous, and `decimal + int` of a
variable needs a cast.

`const` is C#'s: on fields and locals, with a value of a primitive type,
`string` or an enum fixed when compiling, and implicitly static. Constant
strings joined with `+` or compared are constants. String's `+` and `!=` are
written in KGVL by the library, and the compiler takes them for C#'s predefined
operators.

`decimal` is a floating point number in base 10, with 9 significant digits and
an exponent from -999999999 to 999999999, so that `0.1` is exact. It never
throws: a result too large is an infinity, one too close to zero is zero, and
one with no answer is NaN. Rounding is half away from zero, and there is no
negative zero. `Decimal.kgvl` describes it, and `TwoIntDecimal` is the
compiler's implementation of it.
