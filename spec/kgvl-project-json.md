# kgvl-project.json

This file describes the structure of a project's config file.
The project's config file is a **JSON file** which describes properties of the project, such as its **namespace,**
**name, description, version, output directory, etc**. It may contain comments, written with `//` or `/* */`.

Every setting can also be given on the command line, where it overrides the file's value (see
[arguments](/spec/arguments.md)). A directory without this file is compiled as a project when the command line gives
every mandatory setting.

## Structure:
```JSON
{
    "name": "MyProject", // The human-readable name of the project, used for datapack directory name and display purposes. 
                         // May be any string usable as a directory's name: not blank, not "." or "..", and
                         // without control characters or any of < > : " / \ | ? *. Mandatory.

    "description": "This is a cool project!", // The human-readable description of the project, also used for display purposes.
                                              // Optional. If not present, defaults to empty string.

    "version": "1.0.3", // The project's version. Must be in the format "a.b.c.d", where each version specifier is optional except the first.
                        // Optional, if not present, defaults to 1.

    "namespace": "kgvl", // The namespace of the project, will be used for the datapack (so a function call would look like "kgvl_main:x").
                        // Should be kept unique for each datapack. Mandatory.

    "output_directory": "build", // The directory into which the datapack will be outputted. May be a relative or absolute path,
                                 // a relative one being relative to the project's directory. Optional, defaults to "build".

    "main_class": "MyNamespace.Project.MainClass", // The full identifier (path to) of the class containing the Main(...) function.
                                                   // Optional. If not present, the class is the one holding the only Main
                                                   // function of the project's code, which is an error if there is none or
                                                   // more than one.

    "checked_arithmetic": false, // Whether integer arithmetic is checked by default, throwing OverflowException when a result
                                 // does not fit, as if all of the project's code were inside "checked". Code inside
                                 // "unchecked" still wraps around, and the standard library's code stays unchecked.
                                 // See spec/integers.md. Optional, defaults to false.

    "optimization_level": 1, // The optimization level of the compiler, from 0 to 2. See spec/arguments.md.
                             // Optional, defaults to 1.

    "security_level": 1, // The code security level, from 0 to 2. See spec/arguments.md. Optional, defaults to 1.

    "command_limit": 33554432 // The most commands one load or tick operation of the datapack may run: the operation
                              // sets max_command_sequence_length to it while it runs. See spec/runtime.md.
                              // From 256, which the operation's own commands need, to 2147483647. Optional,
                              // defaults to 33554432.
}
```