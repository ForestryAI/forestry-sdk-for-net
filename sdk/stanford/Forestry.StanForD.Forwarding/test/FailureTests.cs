using Forestry.StanForD.Forwarding.Tests.Fragments;
using Xunit;

namespace Forestry.StanForD.Forwarding.Tests
{
    /// <summary>
    /// StanForD spec 004, User Story 1: a partial load that cannot be identified, dated or placed stops the document and
    /// says why, instead of coming out half empty (tasks.md T019, US1-6, FR-013, S0)
    /// </summary>
    /// <remarks>
    /// Test shell written before the review gate (C6); it compiles once T024-T029 build the package
    /// </remarks>
    public sealed class FailureTests
    {
        // T019 - FR-013: without one of these a partial load has no identity or no time
        [Theory]
        [InlineData("Machine", "MachineKey")]
        [InlineData("Load", "LoadKey")]
        [InlineData("PartialLoad", "PartialLoadKey")]
        [InlineData("Load", "UnloadingTime")]
        [InlineData("ForwardedProductionHeader", "CreationDate")]
        public void MissingElement_ItShould_FailNamingIt(string parent, string element)
        {
            // Arrange
            string xml = Fragment.Without(Fragment.Read(Fragment.MinimalForwarding), parent, element);

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => Fragment.Deserialize(xml));

            // Assert
            Assert.Contains(element, exception.Message, StringComparison.Ordinal);
        }

        // T019 - US1-6, FR-013: a landing, delivery or operator the document does not define; the message says which
        // load, too
        [Theory]
        [InlineData("PartialLoad", "LocationKey")]
        [InlineData("PartialLoad", "DeliveryKey")]
        [InlineData("Load", "OperatorKey")]
        public void ReferenceToSomethingUndefined_ItShould_FailNamingTheKeyAndTheLoad(string parent, string key)
        {
            // Arrange
            string xml = Fragment.WithValue(Fragment.Read(Fragment.MinimalForwarding), parent, key, "999");

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => Fragment.Deserialize(xml));

            // Assert
            Assert.Contains($"{key} 999", exception.Message, StringComparison.Ordinal);
            Assert.Contains("4798", exception.Message, StringComparison.Ordinal);
        }

        // T019 - FR-013: a landing of an object the document does not define; without the object there is no contract
        [Fact]
        public void LandingOfAnUndefinedObject_ItShould_FailNamingTheKey()
        {
            // Arrange
            string xml = Fragment.WithValue(Fragment.Read(Fragment.MinimalForwarding), "LocationDefinition", "ObjectKey", "999");

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => Fragment.Deserialize(xml));

            // Assert
            Assert.Contains("ObjectKey 999", exception.Message, StringComparison.Ordinal);
        }

        // T019 - S0: StanForD requires these references; without one, a partial load would be at no landing, for no
        // delivery, or at a landing on no contract
        [Theory]
        [InlineData("PartialLoad", "LocationKey")]
        [InlineData("PartialLoad", "DeliveryKey")]
        [InlineData("LocationDefinition", "ObjectKey")]
        public void MissingReference_ItShould_FailNamingIt(string parent, string key)
        {
            // Arrange
            string xml = Fragment.Without(Fragment.Read(Fragment.MinimalForwarding), parent, key);

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => Fragment.Deserialize(xml));

            // Assert
            Assert.Contains(key, exception.Message, StringComparison.Ordinal);
        }

        // T019 - spec edge case: StanForD writes definitions first; one that comes after the loads is undefined to them
        [Fact]
        public void LandingDefinedAfterTheLoads_ItShould_FailAsUndefined()
        {
            // Arrange
            string xml = Fragment.Read(Fragment.MinimalForwarding);
            int start = xml.IndexOf("<LocationDefinition>", StringComparison.Ordinal);
            int end = xml.IndexOf("</LocationDefinition>", StringComparison.Ordinal) + "</LocationDefinition>".Length;
            string landing = xml[start..end];
            string moved = xml.Remove(start, end - start).Replace("</Machine>", $"{landing}</Machine>", StringComparison.Ordinal);

            // Act
            InvalidDataException exception = Assert.Throws<InvalidDataException>(() => Fragment.Deserialize(moved));

            // Assert
            Assert.Contains("LocationKey 181", exception.Message, StringComparison.Ordinal);
        }
    }
}
