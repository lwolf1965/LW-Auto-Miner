using Keen.VRage.DCS.Components;
using System.Collections.Generic;

namespace ClientPlugin.Probe;

/// <summary>
/// Looks through an entity's component list. Asking an entity for a component by a base type found nothing before (rock
/// was not found even next to it).
/// </summary>
internal static class EntityParts
{
    /// <summary>The first component of the type; null when there is none, or no entity.</summary>
    public static TPart FirstPart<TPart>(this Entity entity) where TPart : class
    {
        if (entity == null) return null;
        foreach (Component component in entity.Components)
        {
            if (component is TPart part) return part;
        }
        return null;
    }

    /// <summary>The type names of the first components, to name an unknown thing in the log.</summary>
    public static string PartNames(this Entity entity, int count)
    {
        List<string> types = new();
        foreach (Component component in entity.Components)
        {
            types.Add(component.GetType().Name);
            if (types.Count == count) break;
        }
        return string.Join(",", types);
    }
}
