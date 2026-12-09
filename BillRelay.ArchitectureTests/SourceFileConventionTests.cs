using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using NUnit.Framework;

using BillRelay.Configuration;

namespace BillRelay.ArchitectureTests
{
    [TestFixture]
    public sealed class SourceFileConventionTests
    {
        private static readonly string sourceRoot = FindRepositoryRoot();

        [Test]
        public static void GivenProductionSources_WhenCheckingFileConventions_ThenEveryFileHasOneMatchingType()
        {
            IReadOnlyList<string> sourceFiles = GetSourceFiles("BillRelay");
            Assert.That(sourceFiles, Is.Not.Empty);

            foreach (string sourceFile in sourceFiles)
            {
                SyntaxTree syntaxTree = Parse(sourceFile);
                List<SyntaxNode> declarations = syntaxTree.GetRoot().DescendantNodes()
                    .Where(node => node is BaseTypeDeclarationSyntax || node is DelegateDeclarationSyntax)
                    .ToList();
                List<SyntaxNode> topLevelDeclarations = declarations
                    .Where(node => node.Parent is CompilationUnitSyntax ||
                        node.Parent is NamespaceDeclarationSyntax)
                    .ToList();
                string fileName = Path.GetFileNameWithoutExtension(sourceFile);
                string[] identifiers = topLevelDeclarations
                    .Select(GetIdentifier)
                    .ToArray();

                Assert.That(
                    identifiers,
                    Has.Length.EqualTo(1),
                    $"{sourceFile} must declare exactly one top-level type.");
                Assert.That(
                    identifiers[0],
                    Is.EqualTo(fileName),
                    $"{sourceFile} must match its declared type name.");
            }
        }

        [Test]
        public static void GivenProductionSources_WhenCheckingSyntax_ThenProjectConventionsAreUsed()
        {
            IReadOnlyList<string> sourceFiles = GetSourceFiles("BillRelay");
            Assert.That(sourceFiles, Is.Not.Empty);

            foreach (string sourceFile in sourceFiles)
            {
                SyntaxTree syntaxTree = Parse(sourceFile);
                CompilationUnitSyntax root = (CompilationUnitSyntax)syntaxTree.GetRoot();

                Assert.That(
                    root.DescendantNodes().OfType<FileScopedNamespaceDeclarationSyntax>(),
                    Is.Empty,
                    $"{sourceFile} must use a block namespace.");
                Assert.That(
                    root.DescendantNodes().OfType<GlobalStatementSyntax>(),
                    Is.Empty,
                    $"{sourceFile} must not use top-level statements.");
                Assert.That(
                    root.DescendantNodes(descendIntoTrivia: true).OfType<NullableDirectiveTriviaSyntax>(),
                    Is.Empty,
                    $"{sourceFile} must not declare #nullable.");
                Assert.That(
                    root.DescendantNodes().OfType<ConditionalExpressionSyntax>(),
                    Is.Empty,
                    $"{sourceFile} must not use the conditional operator.");
                Assert.That(
                    root.DescendantNodes().OfType<TupleExpressionSyntax>(),
                    Is.Empty,
                    $"{sourceFile} must not use tuple expressions.");
                Assert.That(
                    root.DescendantNodes(descendIntoTrivia: true).OfType<RegionDirectiveTriviaSyntax>(),
                    Is.Empty,
                    $"{sourceFile} must not use regions.");
                Assert.That(
                    root.DescendantNodes().OfType<VariableDeclarationSyntax>()
                        .Where(declaration => declaration.Type.IsKind(SyntaxKind.IdentifierName))
                        .Where(declaration => declaration.Type.ToString() == "var"),
                    Is.Empty,
                    $"{sourceFile} must use explicit local types.");
            }
        }

        [Test]
        public static void GivenProductionSources_WhenCheckingNamespaces_ThenNamespaceMatchesFolder()
        {
            foreach (string sourceFile in GetSourceFiles("BillRelay"))
            {
                CompilationUnitSyntax root = (CompilationUnitSyntax)Parse(sourceFile).GetRoot();
                NamespaceDeclarationSyntax? namespaceDeclaration = root.Members
                    .OfType<NamespaceDeclarationSyntax>()
                    .SingleOrDefault();
                Assert.That(namespaceDeclaration, Is.Not.Null, sourceFile);

                string relativeDirectory = Path.GetDirectoryName(Path.GetRelativePath(sourceRoot, sourceFile))
                    ?? string.Empty;
                string expectedNamespace = relativeDirectory.Replace(Path.DirectorySeparatorChar, '.');
                string actualNamespace = namespaceDeclaration!.Name.ToString();
                Assert.That(actualNamespace, Is.EqualTo(expectedNamespace));
                Assert.That(actualNamespace.EndsWith(".Interfaces", StringComparison.Ordinal), Is.False);
                Assert.That(actualNamespace.EndsWith(".Enumerations", StringComparison.Ordinal), Is.False);
                Assert.That(actualNamespace.EndsWith(".Enums", StringComparison.Ordinal), Is.False);
            }
        }

        [Test]
        public static void GivenProductionTypes_WhenCheckingTypeRules_ThenTypesAreExplicitlySealedOrStatic()
        {
            Assembly productionAssembly = typeof(BillRelaySettings).Assembly;

            foreach (Type type in productionAssembly.GetTypes().Where(IsProductionType))
            {
                bool isAllowedBaseType = type == typeof(Services.BillRelayWorker) ||
                    type.BaseType == typeof(object) ||
                    type.IsAbstract;
                Assert.That(
                    type.IsSealed || type.IsInterface || type.IsEnum || isAllowedBaseType,
                    Is.True,
                    $"{type.FullName} must be sealed unless it is an intentional base type.");
            }
        }

        [Test]
        public static void GivenProductionMethods_WhenCheckingParameters_ThenNoMethodHasMoreThanSevenParameters()
        {
            Assembly productionAssembly = typeof(BillRelaySettings).Assembly;
            IEnumerable<MethodBase> methods = productionAssembly.GetTypes()
                .Where(IsProductionType)
                .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic |
                    BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
                .Cast<MethodBase>()
                .Concat(productionAssembly.GetTypes().Where(IsProductionType)
                    .SelectMany(type => type.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic |
                        BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)));

            foreach (MethodBase method in methods)
            {
                Assert.That(
                    method.GetParameters(),
                    Has.Length.LessThanOrEqualTo(7),
                    $"{method.DeclaringType!.FullName}.{method.Name} has too many parameters.");
            }
        }

        private static string GetIdentifier(SyntaxNode node)
        {
            if (node is DelegateDeclarationSyntax delegateDeclaration)
            {
                return delegateDeclaration.Identifier.ValueText;
            }

            return ((BaseTypeDeclarationSyntax)node).Identifier.ValueText;
        }

        private static bool IsProductionType(Type type) =>
            type.Namespace is not null && type.Namespace.StartsWith("BillRelay", StringComparison.Ordinal);

        private static SyntaxTree Parse(string sourceFile)
            => CSharpSyntaxTree.ParseText(
                File.ReadAllText(sourceFile),
                new CSharpParseOptions(LanguageVersion.Latest),
                path: sourceFile);

        private static IReadOnlyList<string> GetSourceFiles(string projectDirectory)
        {
            string root = Path.Combine(sourceRoot, projectDirectory);
            return Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
                .Where(path => !path.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar,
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
