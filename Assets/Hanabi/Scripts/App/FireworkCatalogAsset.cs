using System;
using System.Collections.Generic;
using Hanabi.Core;
using UnityEngine;

namespace Hanabi.App
{
    public sealed class FireworkCatalogAsset : ScriptableObject
    {
        public FireworkAsset[] items = Array.Empty<FireworkAsset>();

        public List<FireworkSpec> Read()
        {
            var result = new List<FireworkSpec>(items.Length);
            foreach (var item in items)
                if (item && item.spec != null)
                    result.Add(item.spec);
            return result;
        }
    }
}
