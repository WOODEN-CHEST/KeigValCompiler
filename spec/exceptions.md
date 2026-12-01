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

After printing the unhandled exception's contents, the datapack "crashes" and does the shutdown code, then disables itself.