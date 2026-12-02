# Arguments.

Describes the commandline arguments of the program.

```
KeigValCompiler <project directory> [settings] [options]
```

The project directory holds the project's source files, and its [config file](/spec/kgvl-project-json.md) if it has
one.


## Settings.

Every setting of the project's config has an argument of its own, named after its key with `-` in place of `_`, so
`main_class` is `--main-class`. An argument overrides the config's value of its setting. Without a config file, the
arguments give every setting, and the mandatory ones have to be given. A setting which is true or false takes `true`
or `false`, as in `--checked-arithmetic false`, so that an argument can turn off what the config turns on.

A relative path given as an argument is relative to the working directory, while one in the config is relative to the
project directory.

| Setting | Argument |
|---|---|
| `name` | `--name` |
| `description` | `--description` |
| `version` | `--version` |
| `namespace` | `--namespace` |
| `output_directory` | `--output-directory` \| `-o` |
| `main_class` | `--main-class` |
| `checked_arithmetic` | `--checked-arithmetic` |
| `optimization_level` | `--optimization-level` \| `-O` |
| `security_level` | `--security-level` \| `-S` |
| `command_limit` | `--command-limit` |


### `--optimization-level` | `-O`

The optimization level of the compiler.

Value is an **integer**, must be in range 0-2.

`0` means no optimization.
`1` means general optimization, skipping the extreme ones.
`2` means full optimization, including even ones which drastically increase compilation time.

Optional, defaults to `1`.


### `--security-level` | `-S`

The code security level.
This refers to how much the final generated code tries to test for tampering or invalid values.
Higher security levels allow safer code that doesn't fail under even extreme circumstances, but
reduces performance.

Value is an **integer**, must be in range 0-2.

`0` means no security.
`1` means basic security.
`2` means full security.

Optional, defaults to `1`.


## Options.

Options are about one run of the compiler rather than the project, so they are only given on the command line.

| Option | Meaning |
|---|---|
| `--help` \| `-h` | Prints every argument the compiler accepts, and exits. |
| `--library <directory>` \| `-l` | Reads the standard library from that directory, instead of the copy beside the compiler. |
| `--parse-only` | Stops after reading the source files. No setting is needed or read. |
| `--check-only` | Stops after checking the code, and writes nothing. No setting is needed or read. |
