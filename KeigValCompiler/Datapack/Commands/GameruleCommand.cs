using System.Globalization;

namespace KeigValCompiler.Datapack.Commands;

/* "gamerule <rule> [<value>]": sets a game rule whose value is an int, or, with no value, queries it, the
 * command's result then being the rule's value. The rule is one of CommandSyntax's, such as
 * max_command_sequence_length, and the value has to lie in the rule's own range, which the game checks:
 * max_command_sequence_length takes any value from 0 up. */
internal sealed class GameruleCommand : DatapackCommand
{
    // Internal fields.
    internal string Rule { get; private init; }

    /* The value the rule is set to, or null when it is queried. */
    internal int? Value { get; private init; }


    // Constructors.
    internal GameruleCommand(string rule, int? value)
    {
        Rule = rule ?? throw new ArgumentNullException(nameof(rule));
        Value = value;
    }


    // Inherited methods.
    internal override string Write(IDatapackNameResolver names)
    {
        ArgumentNullException.ThrowIfNull(names, nameof(names));
        string Text = string.Join(CommandSyntax.ARGUMENT_SEPARATOR, CommandSyntax.GAMERULE, Rule);
        return (Value == null) ? Text : string.Join(CommandSyntax.ARGUMENT_SEPARATOR, Text,
            Value.Value.ToString(CultureInfo.InvariantCulture));
    }
}
