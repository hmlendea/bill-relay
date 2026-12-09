using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using NUnit.Framework;

using BillRelay.Configuration;

namespace BillRelay.ArchitectureTests
{
    [TestFixture]
    public sealed class TestSourceConventionTests
    {
        [Test]
        public static void GivenTestSources_WhenInspectingFixtures_ThenEveryFixtureUsesNUnitAndMatchesItsFile()
        {
            foreach (string sourceFile in GetTestSources())
            {
                CompilationUnitSyntax root = Parse(sourceFile);
                List<ClassDeclarationSyntax> fixtures = root.DescendantNodes()
                    .OfType<ClassDeclarationSyntax>()
                    .Where(type => type.AttributeLists.ToString().Contains("TestFixture", StringComparison.Ordinal))
                    .ToList();
                string fileName = Path.GetFileNameWithoutExtension(sourceFile);

                Assert.That(fixtures, Has.Count.EqualTo(1), $"{sourceFile} must contain one test fixture.");
                Assert.That(fixtures[0].Identifier.ValueText, Is.EqualTo(fileName), sourceFile);
                Assert.That(
                    fixtures[0].Modifiers.Any(SyntaxKind.SealedKeyword),
                    Is.True,
                    $"{sourceFile} test fixtures must be sealed.");
            }
        }

        [Test]
        public static void GivenTestMethods_WhenInspectingNames_ThenBusinessTestsUseGivenWhenThen()
        {
            foreach (string sourceFile in GetTestSources())
            {
                CompilationUnitSyntax root = Parse(sourceFile);
                IEnumerable<MethodDeclarationSyntax> testMethods = root.DescendantNodes()
                    .OfType<MethodDeclarationSyntax>()
                    .Where(method => method.AttributeLists.ToString().Contains("Test", StringComparison.Ordinal));

                foreach (MethodDeclarationSyntax method in testMethods)
                {
                    Assert.That(method.Identifier.ValueText, Does.StartWith("Given"), sourceFile);
                    Assert.That(method.Identifier.ValueText, Does.Contain("_When"), sourceFile);
                    Assert.That(method.Identifier.ValueText, Does.Contain("_Then"), sourceFile);
                }
            }
        }

        [Test]
        public static void GivenTestMethods_WhenInspectingParameters_ThenMethodsHaveAtMostSevenParameters()
        {
            foreach (string sourceFile in GetTestSources())
            {
                CompilationUnitSyntax root = Parse(sourceFile);
                foreach (MethodDeclarationSyntax method in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
                {
                    Assert.That(method.ParameterList.Parameters, Has.Count.LessThanOrEqualTo(7), sourceFile);
                }
            }
        }

        private static CompilationUnitSyntax Parse(string sourceFile)
            => (CompilationUnitSyntax)CSharpSyntaxTree.ParseText(File.ReadAllText(sourceFile)).GetRoot();

        private static IReadOnlyList<string> GetTestSources()
        {
            string root = FindRepositoryRoot();
            return Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
                .Where(path => path.Contains("Tests", StringComparison.Ordinal) &&
                    !path.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar,
                        StringComparison.Ordinal) &&
                    !path.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar,
                        StringComparison.Ordinal))
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();
        }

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
