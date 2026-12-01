# KeigvalLang

KGVL is a high-level programming language which compiles from C#-like code into Minecraft datapacks.


The language has 2 main goals:

1: Provide easy to use high level abstractions to functionality that is typically difficult or unintuitive in Minecraft.
Examples include things such as floating point numbers (though less so with the addition of the compute command), string operations,
data structures, exceptions, accurate raycasting, data queries which are typically hardcoded, and data extraction which usually
requires convoluted methods (such as current UTC time extraction from a player head's skin data).

2: Be blazingly fast. This is more difficult than the first, because all the abstractions and features box the compiler design
to be such that it creates inefficient code which, while works and passes all cases, is very slow. The main counter
to this is deep and exhaustive analysis of the source code in combination with having a million trillion morbillion different
ways of compiling the same code, each with different pros and cons and performance. 
The code analysis would pick the most optimized
compilation route and use that. Another smaller thing that could help is the assumption that the running server is vanilla, since then
things like entity lists or item components or whatever could be hard-coded into the compiler.

The language aims to only aid in the commands part of a datapack. It doesn't try to implement world generation,
loot tables, recipes or that sort of stuff. However, some support for such features does exist.s


## Target.

This compiler (as of the last time this doc was updated) targets VANILLA Minecraft Java 26.3.
    The vanilla tag here is important. It means that the compiled datapacks may not work correctly if there are any
server-side mods which add new entries to registries which cannot be touched by datapacks, such as new items, blocks or entities.
However, the compiler does not assume that there are no other datapacks installed. All compiled packs work with any
other installed datapack. Server mods which do not add new content to the game or drastically change behavior may still
be installed without causing issues to the compiler's datapacks.


## What KGVL offers.

KeigvalLang offers a set of C#-like features in its language with some differences, and a standard library.

**The main difference is the built-in primitive types and that namespaces may hold functions, fields and properties.**

The built-in primitive types are:
* int8: Signed 8-bit integer.
* uint8: Unsigned 8-bit integer.
* int16: Signed 16-bit integer.
* uint16: Unsigned 16-bit integer.
* int32: Signed 32-bit integer.
* uint32: Unsigned 32-bit integer.
* int64: Signed 64-bit integer.
* uint64: Unsigned 64-bit integer.
* float: Floating point number (32-bit).
* decimal: custom decimal number, the compiler's TwoIntDecimal made from two integer numbers.
* char: A java character (2-byte)
* string: a string, basically an array of characters, though Minecraft differentiates them, so they're not the same.
* bool: A boolean
* object: an object

Namespaces in this language may also contain functions, fields and properties.
They can be referenced similarly to how it's done inside a class, as long as that namespace is either the current one or imported.


## How concepts are handled.

The following is a small overview on how certain concepts are handled in the language, whether language
concepts or Minecraft concepts. Details are available in the spec files themselves.

### Integers.
See [integers.md](/spec/integers.md).


### Booleans.
Either NBT bytes or scoreboards.


### Strings.
NBT strings.


### Characters.
Also NBT strings, just single character ones.



### Decimals.
Decimals made with two integers, one the mantissa and one exponent.


### Floats.
Floats are saved as 32-bit floats in NBT, and math is done with them using number providers and the compute command.


### Objects.
NBT objects, each with a unique key, sort of like a pointer address, except static.


### Text components.
See [text.md](/spec/text.md).


### Audiences.
See [audiences.md](/spec/audiences.md).


### Recursion.
Recursion, if required, created local scoreboards by using macros to create unique scoreboard
names for each iteration. It deletes the scoreboards after the recursive function ends.

NBT data may also be created for the recursive functions and deleted afterwards.




## Project structure.

Each KGVL project is placed in a directory. The directory has a `kgvl-project.json` config file which tells
the settings with which the project is built. See [config file specification](/spec/kgvl-project-json.md)
The settings can also be given on the command line, which overrides the file, or gives every setting when there is
no file. See [arguments](/spec/arguments.md).

In this directory, the datapack creator may freely place source code files ending in `.kgvl` and other files.
They may be nested in directories too.

When compiling, the datapack gets outputted into its own directory, which is placed under the project's `build` directory.
The `build` directory may be changed to any other directory by modifying the project's config file, or by the
command line.




## Compiler flow.

The compiler runs in 4 stages.

1: Parsing. The source code is parsed and turned into unverified and potentially invalid
object representation.

2: Validating: The parsed object representation of the code is validated and verified,
any errors are raised.

3: Static analysis: The code's use is analyzed, call sites counted, flow analyzed, etc.

4: Generation: The compiler generates the datapack from the resulting code.


## Standard library.

The compiler comes with a standard library.
The library's member are marked as `builtin`, and almost all of them are `sealed`. Extending
a standard library's class, interface or other member generally isn't intended, there are few exceptions to this.