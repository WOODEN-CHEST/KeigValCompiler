# Generated names

Everything the compiler creates in a datapack gets generated name rather than one derived from source
code. That covers scoreboard objectives, entity tags, and definable items: functions, loot tables, predicates,
number providers and other registry entries. Names follow a fixed pattern, so they never collide with each other
or with other installed datapacks. The compiler does not assume it is the only pack in the world (see
[overview](overview.md)).


## Name providers

A **name provider** hands out names of one kind. The compiler holds one provider for each kind of name, and each
provider has its own counter starting at 0. There is one for objectives, one for tags, one for functions, one for
loot tables, one for int number providers, one for float number providers, and so on. Two kinds can therefore
reuse the same name, because their names never meet.

A provider offers two operations:

- **Request** returns the name for the current counter value and then increases the counter.
- **Peek** returns the name for the current counter value and leaves the counter as it is.

The counter value is turned into text as each kind below describes. A smaller value never gets a longer name.

The project's namespace is part of every name. It comes from the project's [configuration](/spec/kgvl-project-json.md).
It must be a valid identifier namespace: lowercase letters, digits, `_`, `-` and `.`.


## Objectives and entity tags

```
kgvl.<namespace>_<counter in base 62>
```

The base-62 digits are `0`–`9`, then `a`–`z`, then `A`–`Z`, in that order. So 0 is `0`, 10 is `a`, 35 is `z`, 36
is `A`, 61 is `Z`, and 62 is `10`.

Example: with the namespace `abcd`, the 13th objective requested has the counter value 12 and gets the name
`kgvl.abcd_c`.


## Definable items

```
<module namespace>:<counter in base 36>
```

These are entries in a registry, named by an identifier. Each belongs to a module of the datapack, and its namespace
is that module's: `<namespace>_main` for the main module (see [runtime](/spec/runtime.md)). The `kgvl.` prefix is
dropped from the name itself, and only lowercase letters and digits are used, because identifiers are lowercase.

The base-36 digits are `0`–`9`, then `a`–`z`. So the 1st item requested in the main module is `abcd_main:0`, the
11th is `abcd_main:a`, the 36th is `abcd_main:z` and the 37th is `abcd_main:10`.



## Use in the compiler

Code that needs a datapack name asks the right provider for it, and never writes a literal name. One example is the
decimal runtime. It reads and writes scores
(registers), and it uses number provider files that hold lookup tables. Its expression trees refer to registers and
tables abstractly, and the names are filled in from the providers when the commands are written out.

Compiled datapacks will not have hand-written files, so collision can be ignored.

Since the compiler removes all datapack data once the pack finishes running, there is no need for these generated
names to be deterministic.

All functions have generated names, even the load and tick functions, except the
[admin functions](/spec/runtime.md#admin-functions), which operators type, such as `<namespace>_admin:resume`.


## Object names in code.

Objects in the code which are stored as NBT have "object names". They're called named, but
they're more like keys for the objects. It's a concept similar to memory addresses, where each object has a unique
address which identifies it. In this case, each object has a unique name, but the name is constant.

The name is created from 4 32-bit integers joined together. The integer array for the very first object is `[0, 0, 0, 1]`,
so that an invalid object can use a zero array. The name thus becomes `"0001"`. For each created object, the least significant
integer increases by one. When it reaches the integer limit and has to increase again, it increases the next integer by 1 and
sets this one back to 0. This yields `((32 - 1) * 4)` AKA `124` bits to use for numbers of the object name.

The object names are also sometimes used outside of just objects.



## Other names.

Fake player score holders will have the name "#kgvl". It starts with `#`, so that it is never a real player's
score.

The NBT storage in use use "{project_namespace}:main".


## Non-generated names.

In some rarer cases, non-generated names may be used. For example, the main NBT storage's properties used at runtime
have normal root names, such as `Stack` for the call stack, `MessageText` for the text of values put into messages,
`Stopped` and `StoppedBy` for the mark of a datapack stopped for good and what stopped it, and `SavedMaxSequenceLength`
for the command limit an operation restores.