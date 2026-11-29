# Arguments.

Describes the commandline arguments of the program.


## `-Optimization-level` | `-O`

The optimization level of the compiler.

Value is an `**integer**, must be in range 0-2.

`0` means no optimization.
`1` means general optimization, skipping the extreme ones.
`2` means full optimization, including even ones which drastically increase compilation time.

Optional, defaults to `1`.


## `-Security-level` | `-S`

The code security level.
This refers to how much the final generated code tries to test for tampering or invalid values.
Higher security levels allow safer code that doesn't fail under even extreme circumstances, but
reduces performance.

Value is an `**integer**, must be in range 0-2.

`0` means no security.
`1` means basic security.
`2` means full security.

Optional, defaults to `1`.