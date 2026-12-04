using Xunit;

using DeckZa.Tests.Infrastructure;

namespace DeckZa.Tests;

/// <summary>Semua test TASK3-010 berjalan sekuensial pada satu server uji (J2a).</summary>
[CollectionDefinition("deckza")]
public sealed class DeckZaTestCollection : ICollectionFixture<TestServerFixture>;
