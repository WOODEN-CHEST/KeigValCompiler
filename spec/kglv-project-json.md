# kglv-project.json

This file describes the structure of a project's config file.
The project's config file is a **JSON file** which describes properties of the project, such as its **namespace,**
**name, description, version, output directory, etc**.

If a directory does not contain this file, then the directory is not considered a project.

## Structure:
```JSON
{
    "name": "MyProject", // The human-readable name of the project, used for datapack directory name and display purposes. 
                         // May be any string. Mandatory.

    "description": "This is a cool project!", // The human-readable description of the project, also used for display purposes.
                                              // Optional. If not present, defaults to empty string.

    "version": "1.0.3", // The project's version. Must be in the format "a.b.c.d", where each version specifier is optional except the first.
                        // Optional, if not present, defaults to 1.

    "namespace": "kgvl", // The namespace of the project, will be used for the datapack (so a function call would look like "kgvl:x").
                        // Should be kept unique for each datapack. Mandatory.

    "output_directory": "build", // The directory into which the datapack will be outputted. May be a relative or absolute path.
                                 // Optional, defaults to "build".

    "main_class": "MyNamespace.Project.MainClass", // The full identifier (path to) of the class containing the Main(...) function.

    "checked_arithmetic": false // Whether integer arithmetic is checked by default, throwing OverflowException when a result
                                // does not fit, as if all code were inside "checked". Code inside "unchecked" still wraps
                                // around. See spec/integers.md. Optional, defaults to false.
}
```