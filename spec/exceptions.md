# Exceptions.

Exceptions in KGVL are handled with regular control flow, essentially `execute if | unless`, `return`, `function`, etc.

At the start of the datapack, the central exception status is set to clear. This means removing the main storage's `Exception.Current`
data, and clearing the "is in exception" scoreboard flag (generated scoreboard).

When the program encounters an exception, it generates the exception data into the main storage's `Exception.Current` compound. It holds
the exception type, message, stacktrace, etc. Is also sets the exception scoreboard flag to 1.

At each location in the code where an exception could occur, a check is done to see if one has happened. The check is done by
testing the scoreboard tag, not NBT, since the scoreboard tag is faster.

When an exception is found, the control keeps returning from the functions and is passed like that until it hits an exception
handling site. This site then handles the exception the way the user code has specified.

If no handling site is found, then the exception falls through to the base of the call stack and is unhandled.
An unhandled exception gets its ToString variation (type, message, call stack, inner exceptions) printed to the chat.
That is done with the `/say` command because this command prints the output to the logs, whereas the `tellraw` command doesn't.

After printing the unhandled exception's contents, the datapack "crashes" and does the shutdown code, then marks itself
as stopped for good, so that it does not run again. It does not disable itself, since the name a server knows a
datapack by can differ from server to server. The mark is the main storage's `Stopped` tag, which the shutdown code
leaves in place, and which the load and tick functions check first (see [runtime](/spec/runtime.md)). It holds an
identifier of the datapack's build, a hash of the files the compiler wrote, so that a build which changed anything
runs again, while the same build stays stopped. The printed message names the
[admin function](/spec/runtime.md#admin-functions) which removes the mark and starts the datapack again,
`function <namespace>_admin:resume`.

Only an exception nothing handles stops the datapack for good. When `Main` returns, the datapack ends as usual, and runs
again when the datapack is loaded again.