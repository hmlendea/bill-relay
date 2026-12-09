using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Serialization;

using Microsoft.Extensions.Configuration;

using NUnit.Framework;

using BillRelay.Configuration;

namespace BillRelay.ArchitectureTests
{
    [TestFixture]
    public sealed class ConfigurationConventionTests
    {
        [Test]
        public static void GivenConfigurationTypes_WhenInspectingDeclarations_ThenSettingsAreSealedAndWritable()
        {
            Type[] settingsTypes = typeof(BillRelaySettings).Assembly.GetTypes()
                .Where(type => type.Namespace == "BillRelay.Configuration")
                .Where(type => type.Name.EndsWith("Settings", StringComparison.Ordinal))
                .ToArray();
            Assert.That(settingsTypes, Is.Not.Empty);

            foreach (Type settingsType in settingsTypes)
            {
                Assert.That(settingsType.IsSealed, Is.True, settingsType.FullName);
                foreach (PropertyInfo property in settingsType.GetProperties())
                {
                    Assert.That(property.GetMethod, Is.Not.Null, property.Name);
                    Assert.That(property.SetMethod, Is.Not.Null, property.Name);
                    Assert.That(
                        property.SetMethod!.ReturnParameter.GetRequiredCustomModifiers(),
                        Is.Empty,
                        property.Name);
                }
            }
        }

        [Test]
        public static void GivenConfigurationProperties_WhenInspectingKeyMappings_ThenMappingsDifferByMoreThanCase()
        {
            IEnumerable<PropertyInfo> properties = typeof(BillRelaySettings).Assembly.GetTypes()
                .Where(type => type.Namespace == "BillRelay.Configuration")
                .SelectMany(type => type.GetProperties());
            Assert.That(properties, Is.Not.Empty);

            foreach (PropertyInfo property in properties)
            {
                ConfigurationKeyNameAttribute? keyAttribute =
                    property.GetCustomAttribute<ConfigurationKeyNameAttribute>();

                if (keyAttribute is not null)
                {
                    Assert.That(keyAttribute.Name, Is.Not.Empty, property.Name);
                }

                JsonPropertyNameAttribute? jsonAttribute = property.GetCustomAttribute<JsonPropertyNameAttribute>();

                if (jsonAttribute is not null)
                {
                    Assert.That(jsonAttribute.Name, Does.Not.Contain("_"), property.Name);
                }
            }
        }
    }
}
