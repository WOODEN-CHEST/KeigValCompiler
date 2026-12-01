# Audiences.

How messages are sent to players.


## Audiences.

An audience is anything that messages can be sent to: whatever implements the standard library's `IAudience`
interface, in the `KGVL.Server` namespace. Its `SendMessage` shows a [text component](/spec/text.md) in the chat, and
its `SendActionBar` shows one above the hotbar.

An audience only does what a command can do, since that is all a datapack can do. There are no selectors in the
language: which players an audience stands for is the audience's own business, and the compiler turns it into the
target of the command.


## The server.

`MinecraftServer`, in `KGVL.Server`, is the server the datapack runs in. As an audience, it is every player online
when something is sent to it. The server's console is not one of them, since no command sends formatted text to it.

There is one server, so the class has a private constructor, and `MinecraftServer.Instance` is the one object. Its
members are static, so that they are used without that object, as in `MinecraftServer.SendMessage(message)`. The
object is there to be given where an `IAudience` is expected. A static and an instance function cannot have the same
signature, so `MinecraftServer` implements `IAudience` explicitly, each of its functions calling the static one of the
same name.


## In the datapack.

Every audience becomes the target of a command, with an `execute` in front of it where the target needs one. The
server is `@a`.

| Call | Command |
|---|---|
| `SendMessage(message)` | `tellraw <target> <message>` |
| `SendActionBar(message)` | `title <target> actionbar <message>` |

The message is written as the [text components](/spec/text.md#in-the-datapack) describe: into the command itself when
the compiler knows it, or as an `nbt` part reading it from storage.


## What the game provides.

In Minecraft 26.3, `tellraw` and `title` send to players only. Both work out the component's `score`, `selector` and
`nbt` parts for each player they send to, and neither writes what it sends to the server log.
