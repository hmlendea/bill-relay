using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

using NUnit.Framework;

using BillRelay.Configuration;

namespace BillRelay.ArchitectureTests
{
    [TestFixture]
    public sealed class ApiBoundaryTests
    {
        private static readonly Assembly productionAssembly = typeof(BillRelaySettings).Assembly;

        [Test]
        public static void GivenProductionTypes_WhenInspectingNamespaces_ThenOnlyDocumentedNamespacesAreUsed()
        {
            string[] namespaces = GetAuthoredTypes()
                .Select(type => type.Namespace!)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(@namespace => @namespace, StringComparer.Ordinal)
                .ToArray();

            Assert.That(namespaces, Is.Not.Empty);
            Assert.That(
                namespaces.All(@namespace => @namespace == "BillRelay" ||
                    @namespace.StartsWith("BillRelay.", StringComparison.Ordinal)),
                Is.True,
                string.Join(", ", namespaces));
            Assert.That(
                namespaces.Any(@namespace => @namespace.EndsWith(".Interfaces", StringComparison.Ordinal)),
                Is.False);
        }

        [Test]
        public static void GivenProductionTypes_WhenInspectingClasses_ThenEveryServiceHasItsInterface()
        {
            Type[] services = GetAuthoredTypes()
                .Where(type => type.Namespace == "BillRelay.Services" ||
                    type.Namespace == "BillRelay.Services.Attachments")
                .Where(type => type.IsClass && !type.IsAbstract)
                .Where(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                    .Any(method => !method.IsSpecialName))
                .ToArray();
            Assert.That(services, Is.Not.Empty);

            foreach (Type service in services)
            {
                bool hasInterface = productionAssembly.GetTypes()
                    .Where(type => type.IsInterface)
                    .Any(@interface => service.GetInterfaces().Contains(@interface));
                Assert.That(hasInterface, Is.True, $"{service.FullName} must implement a colocated interface.");
            }
        }

        [Test]
        public static void GivenProductionInterfaces_WhenInspectingNames_ThenNamesAreValid()
        {
            Type[] interfaces = productionAssembly.GetTypes().Where(type => type.IsInterface).ToArray();
            Assert.That(interfaces, Is.Not.Empty);

            foreach (Type @interface in interfaces)
            {
                Assert.That(@interface.Name, Does.StartWith("I"));
            }
        }

        [Test]
        public static void GivenProductionAssembly_WhenInspectingReferences_ThenTestAssembliesAreAbsent()
        {
            string[] references = productionAssembly.GetReferencedAssemblies()
                .Select(reference => reference.Name ?? string.Empty)
                .ToArray();

            Assert.That(references, Does.Not.Contain("NUnit"));
            Assert.That(references, Does.Not.Contain("Moq"));
            Assert.That(
                references.Any(reference => reference.Contains("Tests", StringComparison.OrdinalIgnoreCase)),
                Is.False);
        }

        [Test]
        public static void GivenProductionAssembly_WhenInspectingVisibility_ThenFriendAssembliesAreAbsent()
            => Assert.That(
                productionAssembly.GetCustomAttributes<InternalsVisibleToAttribute>(),
                Is.Empty);

        private static IEnumerable<Type> GetAuthoredTypes()
            => productionAssembly.GetTypes()
                .Where(type => !type.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false))
                .Where(type => !type.IsDefined(typeof(System.CodeDom.Compiler.GeneratedCodeAttribute),
                    inherit: false))
                .Where(type => type.Namespace is not null)
                .Where(type => !type.Namespace!.StartsWith("System.", StringComparison.Ordinal));
    }
}
