# Generated names

Status: **draft.** The scheme below is the owner's, described on 2026-11-28; the open questions at the end are not
decided yet.

Everything the compiler creates in a datapack gets a short, generated name rather than one derived from source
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

The project's namespace is part of every name. It will come from a project configuration file the compiler reads,
whose structure is not decided yet. It must be a valid identifier namespace: lowercase letters, digits, `_`, `-`
and `.`.


## Objectives and entity tags

```
kgvl.<namespace>_<counter in base 62>
```

The base-62 digits are `0`–`9`, then `a`–`z`, then `A`–`Z`, in that order. So 0 is `0`, 10 is `a`, 35 is `z`, 36
is `A`, 61 is `Z`, and 62 is `10`.

Example: with the namespace `abcd`, the 13th objective requested has the counter value 12 and gets the name
`kgvl.abcd_c`.

Java 26.3 reads objective names and tags as unquoted strings, which allow `0-9 A-Z a-z _ - . +`
(`StringReader.isAllowedInUnquotedString`), so every name of this form is valid. Both are case-sensitive in game,
which base 62 relies on, since `a` and `A` are different names.


## Definable items

```
<namespace>:<counter in base 36>
```

These are entries in a registry, named by an identifier. The `kgvl.` and namespace prefixes are dropped from the
name itself, and only lowercase letters and digits are used, because identifiers are lowercase.

The base-36 digits are `0`–`9`, then `a`–`z`. So the 1st item requested is `abcd:0`, the 11th is `abcd:a`, the
36th is `abcd:z` and the 37th is `abcd:10`.

A leading digit is allowed: 26.3's `Identifier` accepts `a-z 0-9 _ - .` in a namespace and adds `/` in a path.
Such names can never be read as numbers either. A generated identifier always carries its namespace, and SNBT does
not allow `:` in an unquoted string, so it is always quoted there.


## Use in the compiler

Code that needs a datapack name asks the right provider for it, and never writes a literal name. One example is the
decimal runtime, rebuilt on `/compute` (see `handoff/twointdecimal-compute.md`). It reads and writes scores
(registers), and it uses number provider files that hold lookup tables. Its expression trees refer to registers and
tables abstractly, and the names are filled in from the providers when the commands are written out.


## Open questions

1. **Which namespace do generated definable items go in?** Dropping the project prefix suggests the project's own
   namespace, as in `abcd:c`. Recommended.
2. **Collisions with hand-written files.** If a project can also contain datapack files written by hand in the same
   namespace, `abcd:a` could be taken already. Either the providers skip names that are already present, or
   generated items go under a reserved path such as `abcd:kgvl/a`.
3. **Stability across builds.** Objectives, tags and storage persist in a world. If names follow the order of
   requests, a rebuild that adds one objective early can rename every later one, and the data saved under the old
   names is silently left behind. One answer is a name lock file kept with the project. It records the name each
   item was given; existing items keep their names, and only new items are given new ones. This needs deciding
   before the backend stores anything that has to survive an update.
4. **Determinism.** Names must be requested in a fixed order, such as source order, so that the same project always
   builds to the same datapack.
5. **Score holders.** Fake player names, such as a register's holder, are neither objectives nor identifiers. Do
   they follow a pattern too? They are scoped by their objective, so they may need no prefix at all.
6. **Entry points.** Should functions that people or other packs call, and the load and tick functions, get
   generated names too, or readable fixed ones?
7. **Debugging.** Generated names say nothing about what they are. A name map written next to the datapack, listing
   each generated name and what it stands for, would make the output readable.
8. **The full list of kinds** that get a provider: objectives, tags, functions, loot tables, predicates, item
   modifiers, int and float number providers, storage, advancements, and whatever else the backend generates.
