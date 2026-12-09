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
    public sealed class MemberConventionTests
    {
        private static readonly Assembly productionAssembly = typeof(BillRelaySettings).Assembly;

        [Test]
        public void GivenProductionTypes_WhenInspectingMemberOrder_ThenFieldsPrecedePropertiesAndMethods()
        {
            foreach (string sourceFile in GetProductionSources())
            {
                CompilationUnitSyntax root = Parse(sourceFile);

                foreach (TypeDeclarationSyntax type in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
                {
                    List<int> ranks = type.Members
                        .Select(GetMemberRank)
                        .Where(rank => rank >= 0)
                        .ToList();

                    Assert.That(
                        ranks,
                        Is.EqualTo(ranks.OrderBy(rank => rank).ToList()),
                        $"{sourceFile} must declare fields, then properties, then events, constructors, and methods.");
                }
            }
        }

        [Test]
        public void GivenProductionTypes_WhenInspectingFields_ThenFieldSubgroupsFollowTheDeclaredOrder()
        {
            foreach (string sourceFile in GetProductionSources())
            {
                CompilationUnitSyntax root = Parse(sourceFile);

                foreach (TypeDeclarationSyntax type in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
                {
                    List<int> ranks = type.Members
                        .OfType<FieldDeclarationSyntax>()
                        .Where(field => !field.Modifiers.Any(SyntaxKind.ConstKeyword))
                        .Select(GetFieldRank)
                        .ToList();

                    Assert.That(
                        ranks,
                        Is.EqualTo(ranks.OrderBy(rank => rank).ToList()),
                        $"{sourceFile} must order static readonly, static, readonly, and instance fields.");
                }
            }
        }

        [Test]
        public void GivenProductionTypes_WhenInspectingConstants_ThenPublicConstantValuesAreProperties()
        {
            foreach (string sourceFile in GetProductionSources())
            {
                CompilationUnitSyntax root = Parse(sourceFile);
                IEnumerable<FieldDeclarationSyntax> publicConstants = root.DescendantNodes()
                    .OfType<FieldDeclarationSyntax>()
                    .Where(field => field.Modifiers.Any(SyntaxKind.PublicKeyword) &&
                        field.Modifiers.Any(SyntaxKind.ConstKeyword));

                Assert.That(publicConstants, Is.Empty, $"{sourceFile} must expose constants as properties.");
            }
        }

        [Test]
        public void GivenProductionTypes_WhenInspectingInterfaces_ThenImplementationsAgreeOnParameterNames()
        {
            foreach (Type type in productionAssembly.GetTypes()
                .Where(type => type.IsClass && !type.IsAbstract)
                .Where(type => type.Namespace is not null &&
                    type.Namespace.StartsWith("BillRelay", StringComparison.Ordinal) &&
                    !type.Namespace.EndsWith("ArchitectureTests", StringComparison.Ordinal)))
            {
                foreach (Type @interface in type.GetInterfaces())
                {
                    InterfaceMapping map = type.GetInterfaceMap(@interface);

                    for (int index = 0; index < map.InterfaceMethods.Length; index += 1)
                    {
                        ParameterInfo[] interfaceParameters = map.InterfaceMethods[index].GetParameters();
                        ParameterInfo[] implementationParameters = map.TargetMethods[index].GetParameters();

                        Assert.That(
                            implementationParameters.Select(parameter => parameter.Name),
                            Is.EqualTo(interfaceParameters.Select(parameter => parameter.Name)),
                            $"{type.FullName}.{map.TargetMethods[index].Name}");
                    }
                }
            }
        }

        [Test]
        public void GivenProductionMethods_WhenInspectingAsynchrony_ThenNoAsyncVoidMethodExists()
        {
            foreach (string sourceFile in GetProductionSources())
            {
                CompilationUnitSyntax root = Parse(sourceFile);
                IEnumerable<MethodDeclarationSyntax> asyncVoidMethods = root.DescendantNodes()
                    .OfType<MethodDeclarationSyntax>()
                    .Where(method => method.Modifiers.Any(SyntaxKind.AsyncKeyword))
                    .Where(method => method.ReturnType is PredefinedTypeSyntax predefined &&
                        predefined.Keyword.IsKind(SyntaxKind.VoidKeyword));

                Assert.That(asyncVoidMethods, Is.Empty, $"{sourceFile} must not declare async void methods.");
            }
        }

        [Test]
        public void GivenProductionSources_WhenInspectingLogCalls_ThenEveryCallPassesAnOperationFirst()
        {
            IReadOnlyList<string> sourceFiles = GetProductionSources();
            Assert.That(sourceFiles, Is.Not.Empty);

            foreach (string sourceFile in sourceFiles)
            {
                CompilationUnitSyntax root = (CompilationUnitSyntax)CSharpSyntaxTree
                    .ParseText(File.ReadAllText(sourceFile))
                    .GetRoot();
                IEnumerable<InvocationExpressionSyntax> logCalls = root.DescendantNodes()
                    .OfType<InvocationExpressionSyntax>()
                    .Where(invocation => invocation.Expression is MemberAccessExpressionSyntax access &&
                        access.Name.Identifier.ValueText is "Info" or "Debug" or "Error" or "Warn" or "Warning" &&
                        access.Expression is IdentifierNameSyntax identifier &&
                        identifier.Identifier.ValueText == "logger");

                foreach (InvocationExpressionSyntax logCall in logCalls)
                {
                    ArgumentSyntax firstArgument = ((MemberAccessExpressionSyntax)((InvocationExpressionSyntax)logCall)
                        .Expression).Parent is null
                        ? logCall.ArgumentList.Arguments[0]
                        : logCall.ArgumentList.Arguments[0];
                    string argumentText = firstArgument.Expression.ToString();

                    Assert.That(
                        argumentText.StartsWith("BillRelayOperation.", StringComparison.Ordinal),
                        Is.True,
                        $"{sourceFile} must pass an operation to every log call.");
                }
            }
        }

        private static int GetMemberRank(MemberDeclarationSyntax member)
            => member switch
            {
                FieldDeclarationSyntax => 0,
                PropertyDeclarationSyntax => 1,
                EventDeclarationSyntax => 2,
                ConstructorDeclarationSyntax => 3,
                MethodDeclarationSyntax => 4,
                _ => -1
            };

        private static int GetFieldRank(FieldDeclarationSyntax field)
        {
            bool isStatic = field.Modifiers.Any(SyntaxKind.StaticKeyword);
            bool isReadOnly = field.Modifiers.Any(SyntaxKind.ReadOnlyKeyword);

            if (isStatic && isReadOnly)
            {
                return 1;
            }

            if (isStatic)
            {
                return 2;
            }

            if (isReadOnly)
            {
                return 3;
            }

            return 4;
        }

        private static CompilationUnitSyntax Parse(string sourceFile)
            => (CompilationUnitSyntax)CSharpSyntaxTree.ParseText(File.ReadAllText(sourceFile)).GetRoot();

        private static IReadOnlyList<string> GetProductionSources()
        {
            string root = FindRepositoryRoot();
            return Directory.EnumerateFiles(Path.Combine(root, "BillRelay"), "*.cs", SearchOption.AllDirectories)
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