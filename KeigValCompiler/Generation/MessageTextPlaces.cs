using System.Globalization;
using KeigValCompiler.Datapack.Storage;

namespace KeigValCompiler.Generation;

/* The places of the main storage which a message's bools worked out when the datapack runs are put into as their
 * text, True or False, right before the message is sent, the message reading them from there: a message's first such
 * bool goes into the first place, its second into the second, and so on. Every message of the program shares them,
 * as nothing runs between a message's places being given their texts and the message being sent. Each is a key of
 * its own at the storage's root, made when first asked for. */
internal sealed class MessageTextPlaces
{
    // Static fields.
    private const string KEY_DEBUG_NAME_PREFIX = "message text ";


    // Private fields.
    private readonly List<StoragePlace> _places = new();


    // Internal methods.
    /* The place of a message's bool of this number, counted from 0. */
    internal StoragePlace Get(int number)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(number, nameof(number));
        while (_places.Count <= number)
        {
            _places.Add(new(StorageKey.CreateGenerated(KEY_DEBUG_NAME_PREFIX
                + _places.Count.ToString(CultureInfo.InvariantCulture))));
        }
        return _places[number];
    }

    /* Whether a key at the storage's root is one of the places. */
    internal bool IsPlaceRoot(StorageKey root)
    {
        ArgumentNullException.ThrowIfNull(root, nameof(root));
        return _places.Any(place => place.Root.Equals(root));
    }
}
