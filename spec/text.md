# Text.

How formatted text is made in the language, and how it is stored and sent in the datapacks.


## Text components.

Minecraft shows formatted text as text components: text with a colour and a style, which other components can be
appended to as its parts. The standard library's `TextComponent` class, in the `KGVL.Text` namespace, is one.

A `TextComponent` never changes once made. Its methods which change something, such as `WithColor`, return a new
component and leave the original as it is.

One `TextComponent` class stands for every kind of component the game has. Which kind a component is, plain text or
a translated text for example, is part of its value, not of its type. Components are made by the class's static
`Create` functions: `Create` makes plain text, and every other kind has its own, named after it, such as
`CreateTranslatable`. `TextComponent.Empty` is a component with no text and no style, and `CreateEmpty` is another
way to reach it.

A string converts implicitly to a `TextComponent` of plain text, so a string can be given wherever a component is
expected. `Append` adds a component to another as its last part. `+` joins two components so that each keeps its own
style: the result is a component with no text and no style of its own, holding the two as its parts, which the game
writes as `["", a, b]`. Joining more, as `a + b + c`, gives the same as one such component holding them all.


### Style.

A component's colour is a `TextColor`, a red, green and blue value. The game's 16 named colours are static properties
of `TextColor`, such as `TextColor.Gold`, and a colour equal to one of them is written as its name in the datapack.

Bold, italic, underlined, strikethrough and obfuscated are each a `bool?`, where `null` means that the component is as
its parent is. A part is as its parent is in every style it does not set, as in the game.


### Builders.

`TextComponentBuilder` makes a component in steps. A builder is made by `TextComponentBuilder.Create`, by
`TextComponent.CreateBuilder`, which takes the same arguments, or from a component by its `ToBuilder`, which starts from
that component. Given no arguments, `TextComponentBuilder.Create` and `TextComponent.CreateBuilder` start from the empty
component. The builder's `Set` methods, such as `SetColor`, and its `Append` change the builder and return it, so that
calls can be chained, and `Build` makes the component.

Only the builder changes. A component's own methods are named `With`, such as `WithColor`, and return a new component.


### Interpolated strings.

An interpolated string converted to a `TextComponent` is made into a component part by part, rather than into a
string first. The text between the values is a part, and so is each value, so
`TextComponent message = $"Fibonacci({n}) = {result}";` is a component of four parts. A value which is a component
stays one, with its own style. Which values are components is decided by their types, so a component given as an
`object` is put in as its text. Every other value is put in as the text its `ToString` gives, as an `int`'s digits or
a `bool`'s `True` or `False`, and a null as nothing, as in an interpolated string.


## In the datapack.

A `TextComponent` is stored as the NBT the game reads as a text component, in the variable or field holding it, as a
string is.

A component made only from values known when compiling is worked out by the compiler and written into the command
itself. A gold "Hello World!" sent to every player is `tellraw @a {text:"Hello World!",color:"gold"}`.

A component made while the datapack runs is kept in storage, and sent by a command which reads it from there, so that
no macro is needed: `tellraw @a {storage:"<storage>",nbt:"<path>",interpret:true}`.

The values in a component made from an interpolated string are as they were when it was made. When the component is
sent right away, the command may read an `int` or a string where it is: an `int` in a score through a `score` part, and
an `int` or a string in storage through an `nbt` part. Other values, and every value in a component which is kept, are
put in as their text. An `int` is put in as its text by storing it into an int tag and reading that tag as a string,
which needs no macro.

A `bool` in a component sent right away is put in as its text through the main storage's `MessageText` compound:
right before the command sending the component, a key of the compound is given `"False"`, then `"True"` when the
`bool` is true, and the command reads the key with an `nbt` part with `interpret:true`. The n-th such `bool` of a
message uses the n-th key, which every message shares, as nothing runs between a message's keys being given their
texts and the message being sent. The end of the datapack's run removes the compound.


## What the game provides.

In Minecraft 26.3:
* A text component is a string, a list or a compound. A string is plain text, and a list is its first component with
  the others as its parts. A compound has one of the keys `text`, `translatable`, `score`, `selector`, `keybind`, `nbt`
  and `object`, which says what kind it is, the style keys `color`, `shadow_color`, `bold`, `italic`, `underlined`,
  `strikethrough`, `obfuscated`, `font`, `insertion`, `click_event` and `hover_event`, and `extra`, the list of its parts.
* `tellraw` sends a component to players only. It works out the component's `score`, `selector` and `nbt` parts for
  each player it sends to, and what it sends is never written to the server log.
* An `nbt` part reads a tag from a block, an entity or storage. With `interpret:true` the tag is read as a component, so
  a component kept in storage is sent as it is. Without it the tag is shown as text, and with `plain:true` too, an int
  tag shows as its digits, while a string tag shows in quotes.
* A `score` part shows a score as its digits, unless a number format has been set for the score or its objective,
  which the datapack never does.
* `data modify ... set string` of a number tag writes the tag as text: an int tag gives its digits, so `-1234` becomes
  `"-1234"`, while other number tags keep their suffix, a byte `7b` becoming `"7b"`.
