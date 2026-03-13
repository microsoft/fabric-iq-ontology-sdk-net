// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.FabricIQ.Ontology.Models;

internal static class OntologyIdGenerator
{
    // IDs less than or equal to these thresholds are reserved for system-defined types.
    private const ulong DefaultEntityTypeMinLimit = 10000;
    private const long DefaultRelationshipTypeMinLimit = 100000;
    private static readonly object s_randomLock = new();
    private static readonly Random s_random = new();

    public static long NextEntityTypeId() => GenerateEntityTypeIdWithMinLimit(DefaultEntityTypeMinLimit);

    public static long NextRelationshipTypeId() => GenerateRelationshipTypeIdWithMinLimit(DefaultRelationshipTypeMinLimit);

    public static long NextPropertyId() => GeneratePositiveRandomLong();

    private static long GenerateEntityTypeIdWithMinLimit(ulong minLimit)
    {
        for (var i = 0; i < 100; i++)
        {
            var randomLong = GeneratePositiveRandomLong();
            var generatedId = unchecked((ulong)Math.Abs(randomLong)) & 0xFFFFFFFFFFFF;

            if (generatedId > minLimit)
            {
                return (long)generatedId;
            }
        }

        throw new InvalidOperationException("Failed to generate unique entity type id.");
    }

    private static long GenerateRelationshipTypeIdWithMinLimit(long minLimit)
    {
        for (var i = 0; i < 100; i++)
        {
            var generatedId = GeneratePositiveRandomLong();

            if (generatedId > minLimit)
            {
                return generatedId;
            }
        }

        throw new InvalidOperationException("Failed to generate unique relationship type id.");
    }

    private static long GeneratePositiveRandomLong()
    {
        var timestamp = DateTimeOffset.UtcNow.Ticks;
        var timestampPart = (timestamp >> 10) & 0xFFFFFFFF;
        var randomPart = NextUInt32();
        var randomLong = (timestampPart << 32) | randomPart;

        return Math.Abs(randomLong);
    }

    private static long NextUInt32()
    {
        lock (s_randomLock)
        {
            // Equivalent to Random.Shared.NextInt64(0, 0x100000000) for netstandard2.0.
            return ((long)s_random.Next(0, 1 << 16) << 16) | (uint)s_random.Next(0, 1 << 16);
        }
    }
}
