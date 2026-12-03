using System.Globalization;
using KeigValCompiler.Datapack;
using KeigValCompiler.Datapack.Storage;

namespace KeigValCompiler.Generation;

/* The places of the main storage which a message's bools worked out when the datapack runs are put into as their
 * text, True or False, right before the message is sent, the message reading them from there: a message's first such
 * bool goes into the first place, its second into the second, and so on. Every message of the program shares them,
 * as nothing runs between a message's places being given their texts and the message being sent. Each is a key of
 * its own, made when first asked for, in the compound "MessageText" at the storage's root, which giving a place its
 * text makes when the storage has none. */
internal sealed class MessageTextPlaces
{
    // Static fields.
    private const string KEY_DEBUG_NAME_PREFIX = "message text ";


    // Internal fields.
    /* The key at the storage's root of the compound holding the places. */
    internal StorageKey Root { get; } = StorageKey.CreateFixed(DatapackSyntax.MESSAGE_TEXT_KEY);


    // Private fields.
    private readonly List<StoragePlace> _places = new();


    // Internal methods.
    /* The place of a message's bool of this number, counted from 0. */
    internal StoragePlace Get(int number)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(number, nameof(number));
        while (_places.Count <= number)
        {
            _places.Add(new StoragePlace(Root).Key(StorageKey.CreateGenerated(KEY_DEBUG_NAME_PREFIX
                + _places.Count.ToString(CultureInfo.InvariantCulture))));
        }
        return _places[number];
    }
}
