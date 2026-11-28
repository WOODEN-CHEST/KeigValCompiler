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
Integers up to and 32-bits are either scoreboards or NBT integers, but with limits enforced.



### Booleans.





### Strings.


### Characters.




### Decimals.


### Floats.



### Objects.


## Project structure.

Each KGVL project is placed in a directory. The directory must have a `kgvl-project.json` config file which tells
the settings with which the project is built. See [config file specification](/spec/kglv-project-json.md)

In this directory, the datapack creator may freely place source code files ending in `.kgvl` and other files.
They may be nested in directories too.

When compiling, the datapack gets outputted into its own directory, which is placed under the project's `build` directory.
The `build` directory may be changed to any other directory by modifying the project's config file.
