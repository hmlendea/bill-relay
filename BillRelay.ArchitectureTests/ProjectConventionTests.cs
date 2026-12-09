using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;

using NUnit.Framework;

namespace BillRelay.ArchitectureTests
{
    [TestFixture]
    public sealed class ProjectConventionTests
    {
        [Test]
        public static void GivenSolutionProjects_WhenInspectingProjectFiles_ThenRequiredProjectSettingsAreDeclared()
        {
            string root = FindRepositoryRoot();
            string[] projectFiles = Directory.EnumerateFiles(root, "*.csproj", SearchOption.AllDirectories)
                .Where(path => !path.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar,
                    StringComparison.Ordinal) &&
                    !path.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar,
                        StringComparison.Ordinal))
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();
            Assert.That(projectFiles, Is.Not.Empty);

            foreach (string projectFile in projectFiles)
            {
                XDocument project = XDocument.Load(projectFile);
                XElement propertyGroup = project.Descendants("PropertyGroup").First();
                Assert.That(GetProperty(propertyGroup, "TargetFramework"), Is.EqualTo("net10.0"), projectFile);
                Assert.That(GetProperty(propertyGroup, "ImplicitUsings"), Is.EqualTo("disable"), projectFile);
                Assert.That(GetProperty(propertyGroup, "LangVersion"), Is.EqualTo("latest"), projectFile);
                Assert.That(GetProperty(propertyGroup, "Nullable"), Is.EqualTo("enable"), projectFile);
                Assert.That(GetProperty(propertyGroup, "IsPackable"), Is.EqualTo("false"), projectFile);
                Assert.That(project.Descendants("InternalsVisibleTo"), Is.Empty, projectFile);

                bool isTestProject = string.Equals(
                    GetProperty(propertyGroup, "IsTestProject"),
                    "true",
                    StringComparison.OrdinalIgnoreCase);
                if (isTestProject)
                {
                    Assert.That(GetProperty(propertyGroup, "ExcludeFromCodeCoverage"), Is.EqualTo("true"), projectFile);
                }
            }
        }

        [Test]
        public static void GivenProjectFiles_WhenInspectingPackageReferences_ThenReferencesAreAlphabetical()
        {
            foreach (string projectFile in GetProjectFiles())
            {
                XDocument project = XDocument.Load(projectFile);
                string[] packageNames = project.Descendants("PackageReference")
                    .Select(reference => (string?)reference.Attribute("Include") ?? string.Empty)
                    .ToArray();
                string[] sortedNames = packageNames.OrderBy(name => name, StringComparer.Ordinal).ToArray();

                Assert.That(packageNames, Is.EqualTo(sortedNames), projectFile);
            }
        }

        [Test]
        public static void GivenSolutionFile_WhenInspectingProjects_ThenStructureAndOrderingAreValid()
        {
            string solutionPath = Path.Combine(FindRepositoryRoot(), "BillRelay.slnx");
            XDocument solution = XDocument.Load(solutionPath);
            Assert.That(solution.Declaration, Is.Null);
            Assert.That(solution.Root!.Name.LocalName, Is.EqualTo("Solution"));
            Assert.That(solution.Root.Attributes(), Is.Empty);

            List<XElement> projects = solution.Root.Elements("Project").ToList();
            Assert.That(projects, Is.Not.Empty);
            Assert.That(
                projects.All(project => project.Attributes().Count() == 1 &&
                    project.Attribute("Path") is not null),
                Is.True);
            Assert.That(
                projects.Select(project => (string)project.Attribute("Path")!)
                    .ToArray(),
                Is.EqualTo(new[]
                {
                    "BillRelay/BillRelay.csproj",
                    "BillRelay.ArchitectureTests/BillRelay.ArchitectureTests.csproj",
                    "BillRelay.IntegrationTests/BillRelay.IntegrationTests.csproj",
                    "BillRelay.UnitTests/BillRelay.UnitTests.csproj"
                }));
        }

        private static string GetProperty(XElement propertyGroup, string name)
            => propertyGroup.Element(name)?.Value ?? string.Empty;

        private static IEnumerable<string> GetProjectFiles()
            => Directory.EnumerateFiles(FindRepositoryRoot(), "*.csproj", SearchOption.AllDirectories)
                .Where(path => !path.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar,
                    StringComparison.Ordinal) &&
                    !path.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar,
                        StringComparison.Ordinal))
                .OrderBy(path => path, StringComparer.Ordinal);

        private static string FindRepositoryRoot()
        {
            DirectoryInfo? directory = new(AppContext.BaseDirectory);

            while (directory is not null)
            {
                if (File.Exists(Path.Combine(directory.FullName, "BillRelay.slnx")))
                {
                    return directory.FullName;
                }

                directory = directory.Parent;
            }

            throw new DirectoryNotFoundException("The BillRelay repository root could not be located.");
        }
    }
}
