namespace KeigValCompiler.Semantician.Binding;

/* Why a function a call could be to cannot take its arguments, as C#'s compiler tells the reasons apart, or None
 * for one which can. */
internal enum CallFailure
{
    None,

    /* An argument naming a parameter out of its position is followed by one which names none. */
    BadNonTrailingNamedArgument,

    /* An argument has no parameter to go to: there are too many, or one follows an argument which named a
     * parameter out of its position or the "params" parameter. */
    NoCorrespondingParameter,

    /* An argument names a parameter the function does not have. */
    NoCorrespondingNamedParameter,

    /* An argument names a parameter an argument before it already goes to by its position. */
    NameUsedForPositional,

    /* A parameter with no default value is given no argument. */
    RequiredParameterMissing,

    /* Two arguments name the same parameter. */
    DuplicateNamedArgument,

    /* The type arguments written for the function do not satisfy its generic parameters' constraints. */
    ConstraintFailure,

    /* An argument does not convert to its parameter's type, or is passed otherwise than the parameter is. */
    BadArgument,

    /* The function could take the arguments, but is an instance function where there is no object for it to run
     * on, or a static one reached through a value. */
    StaticInstanceMismatch,

    /* The function could take the arguments, but one declared in a type deriving from its type could too, and
     * the call is to the latter, as C# chooses among functions of the most derived types. */
    LessDerived
}
