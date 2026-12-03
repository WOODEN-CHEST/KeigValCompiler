using System.Globalization;
using KeigValCompiler.Datapack.NumberProviders;
using KeigValCompiler.Datapack.Storage;
using KeigValCompiler.Datapack.Text;
using KeigValCompiler.Error;
using KeigValCompiler.Generation.Lowered;
using KeigValCompiler.Semantician.Binding;
using KeigValCompiler.Semantician.Bound;
using KeigValCompiler.Semantician.Library;
using KeigValCompiler.Semantician.Member.Code;

namespace KeigValCompiler.Generation;

/* Lowers a message given straight to SendMessage or SendActionBar, which sends it at once, as spec/text.md says a
 * component sent right away is written: known when compiling but for the ints and bools in it worked out when the
 * datapack runs, which the command reads as it sends the message. Those values are worked out first, from left to
 * right, as C# works them out, each into a register holding it until the message is sent, and the message reads
 * them there: an int by a score part, and a bool by a storage part reading its text, True or False, which is put
 * into a place of the main storage right before the message is sent. A value worked out into a constant after all,
 * as an assignment of one is, is put in as its text.
 *
 * The ValueEvaluator works the message out twice: first to find the values worked out when the datapack runs, in the
 * order C# works them out, which the ValueLowerer then lowers together, so that an operand reading a variable which
 * a later value changes is copied first, and then with the part reading each. What the compiler does not write into
 * a command is reported as the message's problem, and a value it does not turn into commands as that value's. */
internal sealed class MessageLowerer
{
    // Static fields.
    private const string STAND_IN_NAME = "a value worked out when the datapack runs";


    // Private fields.
    private readonly ErrorRepository _errorCreator;
    private readonly ValueLowerer _valueLowerer;
    private readonly MessageTextPlaces _textPlaces;
    private readonly ValueEvaluator _values;

    /* What the part standing in for one reading a value reads while the message is first worked out, so that the
     * stand-in is a part read when the command runs, as the one it stands in for is, rather than known text. */
    private readonly Register _standIn = new(STAND_IN_NAME);


    // Constructors.
    internal MessageLowerer(ErrorRepository errorCreator, ValueLowerer valueLowerer, MessageTextPlaces textPlaces)
    {
        _errorCreator = errorCreator ?? throw new ArgumentNullException(nameof(errorCreator));
        _valueLowerer = valueLowerer ?? throw new ArgumentNullException(nameof(valueLowerer));
        _textPlaces = textPlaces ?? throw new ArgumentNullException(nameof(textPlaces));
        _values = new(errorCreator);
    }


    // Internal methods.
    /* The statements working out a message's values worked out when the datapack runs, then sending it, or a
     * NotLoweredException, at the line of what is sent, for a message the compiler does not write into a
     * command. */
    internal List<LoweredStatement> Lower(BoundExpression message, bool isActionBar, Statement? sent)
    {
        ArgumentNullException.ThrowIfNull(message, nameof(message));

        List<BoundExpression> RunTime = new();
        if (!_values.TryGetMessage(message, value => Record(RunTime, value), out _, out ErrorCreateOptions? Problem))
        {
            throw new NotLoweredException(Problem ?? _errorCreator.MessageNotGenerated.CreateOptions(), sent);
        }

        (List<LoweredStatement> Statements, List<ScoreOperand> Operands) = _valueLowerer.LowerValues(RunTime);
        Dictionary<BoundExpression, TextComponentValue> Parts = new(ReferenceEqualityComparer.Instance);
        List<(StoragePlace Place, Register Value)> BoolTexts = new();
        for (int Index = 0; Index < RunTime.Count; Index++)
        {
            bool IsBool = NumericTypes.IsLibraryType(RunTime[Index].Type!, LibraryTypes.Boolean);
            Parts.Add(RunTime[Index], GetPart(Operands[Index], IsBool, BoolTexts));
        }
        if (!_values.TryGetMessage(message, value => Parts[value], out TextComponentValue? Sent, out _))
        {
            throw new InvalidOperationException("A message worked out once is not worked out again with the parts "
                + "reading its values.");
        }
        Statements.Add(new LoweredSendMessage(Sent!, isActionBar, BoolTexts));
        return Statements;
    }


    // Private methods.
    /* Records a value worked out when the datapack runs, while the message is first worked out, giving a part which
     * stands in for the one reading it. */
    private TextComponentValue Record(List<BoundExpression> runTime, BoundExpression value)
    {
        runTime.Add(value);
        return TextComponentValue.ScoreOf(_standIn);
    }

    /* The part showing a value lowered as an operand: a constant as its text, an int's register by a score part,
     * and a bool's register by a storage part reading the next place of the message's bools. */
    private TextComponentValue GetPart(ScoreOperand operand,
        bool isBool,
        List<(StoragePlace Place, Register Value)> boolTexts)
    {
        if (operand.IsConstant)
        {
            return TextComponentValue.PlainText(!isBool ? operand.Constant.ToString(CultureInfo.InvariantCulture)
                : ((operand.Constant != 0) ? KGVL.BOOLEAN_TRUE_TEXT : KGVL.BOOLEAN_FALSE_TEXT));
        }
        if (!isBool)
        {
            return TextComponentValue.ScoreOf(operand.Register!);
        }
        StoragePlace Place = _textPlaces.Get(boolTexts.Count);
        boolTexts.Add((Place, operand.Register!));
        return TextComponentValue.StoredAt(Place);
    }
}
