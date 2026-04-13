// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk.Models;

internal static class OntologyIdGenerator
{
    // IDs less than or equal to these thresholds are reserved for system-defined types.
    private const ulong _defaultEntityTypeMinLimit = 10000;
    private const long _defaultRelationshipTypeMinLimit = 100000;
    private static readonly object _randomLock = new();
    private static readonly Random _random = new();

    public static long NextEntityTypeId()
    {
        return GenerateEntityTypeIdWithMinLimit(_defaultEntityTypeMinLimit);
    }

    public static long NextRelationshipTypeId()
    {
        return GenerateRelationshipTypeIdWithMinLimit(_defaultRelationshipTypeMinLimit);
    }

    public static long NextPropertyId()
    {
        return GeneratePositiveRandomLong();
    }

    private static long GenerateEntityTypeIdWithMinLimit(ulong minLimit)
    {
        for (int i = 0; i < 100; i++)
        {
            long randomLong = GeneratePositiveRandomLong();
            ulong generatedId = unchecked((ulong)Math.Abs(randomLong)) & 0xFFFFFFFFFFFF;

            if (generatedId > minLimit)
            {
                return (long)generatedId;
            }
        }

        throw new InvalidOperationException("Failed to generate unique entity type id.");
    }

    private static long GenerateRelationshipTypeIdWithMinLimit(long minLimit)
    {
        for (int i = 0; i < 100; i++)
        {
            long generatedId = GeneratePositiveRandomLong();

            if (generatedId > minLimit)
            {
                return generatedId;
            }
        }

        throw new InvalidOperationException("Failed to generate unique relationship type id.");
    }

    private static long GeneratePositiveRandomLong()
    {
        long timestamp = DateTimeOffset.UtcNow.Ticks;
        long timestampPart = (timestamp >> 10) & 0xFFFFFFFF;
        long randomPart = NextUInt32();
        long randomLong = (timestampPart << 32) | randomPart;

        return Math.Abs(randomLong);
    }

    private static long NextUInt32()
    {
        lock (_randomLock)
        {
            // Equivalent to Random.Shared.NextInt64(0, 0x100000000) for netstandard2.0.
            return ((long)_random.Next(0, 1 << 16) << 16) | (uint)_random.Next(0, 1 << 16);
        }
    }
}
