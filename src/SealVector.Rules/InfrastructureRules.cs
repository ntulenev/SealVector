using System.Collections.Immutable;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace SealVector.Rules;

/// <summary>
/// Rejects filesystem, network and database operations in domain code.
/// </summary>
internal static class InfrastructureRules
{
    /// <summary>
    /// Registers project-specific restrictions on storage, provider and workflow dependencies.
    /// </summary>
    /// <param name="start">
    /// Registration context for the current compilation.
    /// </param>
    /// <param name="tests">
    /// Whether the current compilation belongs to a test project.
    /// </param>
    internal static void Register(CompilationStartAnalysisContext start, bool tests)
    {
        if (tests || !start.Options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue(
            "build_property.MSBuildProjectDirectory", out string? root))
        {
            return;
        }
        var project = start.Compilation.AssemblyName;
        if (project is not ("SealVector" or "SealVector.Transport" or "SealVector.Models"
            or "SealVector.Resolution.Contracts" or "Playground.Routing"
            or "SealVector.Abstractions" or "Playground.Logic" or "SealVector.Logic" or "Playground.Sports"
            or "SealVector.Resolution" or "Playground" or "Playground.Models" or "Playground.Abstractions"))
        {
            return;
        }
        bool Inside(string path, string folder) =>
            path.StartsWith(Path.Combine(root, folder) + Path.DirectorySeparatorChar, _pathComparison);
        bool Workflow(string path) => project is "SealVector.Logic" or "Playground.Routing" or "Playground.Logic"
            || project == "Playground" && Inside(path, "Search")
            || project is "Playground.Sports" or "SealVector.Resolution"
                && (Inside(path, "Matching") || Inside(path, "Roster") || Inside(path, "Competitions")
                    || Inside(path, "Experiments"));
        bool model = project is "SealVector" or "SealVector.Models" or "SealVector.Abstractions"
            or "SealVector.Transport" or "SealVector.Resolution.Contracts" or "Playground.Models"
            or "Playground.Abstractions";

        if (project == "Playground.Routing")
        {
            start.RegisterSyntaxNodeAction(CheckRoute, SyntaxKind.IdentifierName, SyntaxKind.GenericName);
        }
        if (model && project != "SealVector.Transport")
        {
            start.RegisterSyntaxNodeAction(CheckSerializationAttribute, SyntaxKind.Attribute);
        }
        if (project is "Playground.Logic" or "Playground.Sports" or "SealVector.Resolution")
        {
            start.RegisterSyntaxNodeAction(context =>
            {
                if (!Workflow(context.Node.SyntaxTree.FilePath))
                {
                    return;
                }
                var symbol = context.SemanticModel.GetSymbolInfo(context.Node, context.CancellationToken).Symbol;
                if (symbol is not INamedTypeSymbol type)
                {
                    return;
                }
                if (project == "Playground.Logic" && ForbiddenLogicType(type)
                    || type.ContainingAssembly?.Name == "SealVector.Embeddings"
                    || type.DeclaringSyntaxReferences.Any(site => Inside(site.SyntaxTree.FilePath, "Storage")
                        || Inside(site.SyntaxTree.FilePath, "Reporting")
                        || Inside(site.SyntaxTree.FilePath, "Adapters")))
                {
                    context.ReportDiagnostic(Diagnostic.Create(RulesAnalyzer.WorkflowInfrastructure,
                        context.Node.GetLocation(), type.Name));
                }
            }, SyntaxKind.IdentifierName, SyntaxKind.GenericName);
        }

        start.RegisterOperationAction(context =>
        {
            if (!model && !Workflow(context.Operation.Syntax.SyntaxTree.FilePath))
            {
                return;
            }
            var owner = context.Operation switch
            {
                IInvocationOperation call => call.TargetMethod.ContainingType,
                IMethodReferenceOperation reference => reference.Method.ContainingType,
                IObjectCreationOperation creation => creation.Constructor?.ContainingType,
                IPropertyReferenceOperation property => property.Property.ContainingType,
                _ => null
            };
            for (var type = owner; type is not null; type = type.BaseType)
            {
                if (IsInfrastructure(type)
                    || context.Operation is IInvocationOperation service && DependencyRules.IsServiceOperation(
                        service.TargetMethod)
                    || context.Operation is IInvocationOperation callOp
                    && OpensFile(callOp.TargetMethod) || context.Operation is IMethodReferenceOperation method
                    && OpensFile(method.Method) || context.Operation is IObjectCreationOperation creationOp
                    && OpensPath(creationOp))
                {
                    context.ReportDiagnostic(Diagnostic.Create(model
                        ? RulesAnalyzer.ModelInfrastructure : RulesAnalyzer.WorkflowInfrastructure,
                        context.Operation.Syntax.GetLocation(), type.Name));
                    return;
                }
            }
        }, OperationKind.Invocation, OperationKind.ObjectCreation, OperationKind.PropertyReference,
            OperationKind.MethodReference);
    }

    private static bool ForbiddenLogicType(INamedTypeSymbol type)
    {
        if (type.ContainingAssembly.Name is "Playground" or "Playground.Sports" or "Playground.Infrastructure"
            or "Playground.Routing" or "SealVector" or "SealVector.Logic" or "SealVector.Client"
            or "SealVector.Persistence" or "SealVector.Resolution" or "SealVector.Transport")
        {
            return true;
        }

        var scope = type.ContainingNamespace.ToDisplayString();
        if (scope is "System.IO.Abstractions" or "Microsoft.Extensions.DependencyInjection"
            || scope == "System" && type.Name == "IServiceProvider")
        {
            return true;
        }
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (IsInfrastructure(current))
            {
                return true;
            }
        }
        return false;
    }

    private static void CheckRoute(SyntaxNodeAnalysisContext context)
    {
        var symbol = context.SemanticModel.GetSymbolInfo(context.Node, context.CancellationToken).Symbol;
        var type = symbol as INamedTypeSymbol ?? symbol?.ContainingType;
        if (type is null)
        {
            return;
        }

        bool forbidden = type.ContainingAssembly?.Name switch
        {
            "SealVector.Abstractions" => type.ToDisplayString() is not
                ("SealVector.Abstractions.Collections.ICollectionService"
                or "SealVector.Abstractions.Collections.IRecordService"
                or "SealVector.Abstractions.Embeddings.IEmbeddingInfoService"
                or "SealVector.Abstractions.Collections.IImportService"
                or "SealVector.Abstractions.Search.ISearchService"
                or "SealVector.Abstractions.Analysis.ICollectionAnalysis"
                or "SealVector.Abstractions.Analysis.IInteractiveAnalysis"),
            "SealVector.Resolution.Contracts" => type.TypeKind == TypeKind.Interface
                && type.ToDisplayString() != "SealVector.Resolution.Contracts.Matching.ITeamResolution",
            "SealVector.Models" => type.IsStatic || type.Name == "VectorIndex",
            _ => false
        };
        if (forbidden)
        {
            context.ReportDiagnostic(Diagnostic.Create(RulesAnalyzer.RouteBoundary, context.Node.GetLocation(),
                type.Name));
        }
    }

    private static void CheckSerializationAttribute(SyntaxNodeAnalysisContext context)
    {
        var symbol = context.SemanticModel.GetSymbolInfo(context.Node, context.CancellationToken).Symbol;
        if (symbol?.ContainingNamespace.ToDisplayString() == "System.Text.Json.Serialization")
        {
            context.ReportDiagnostic(Diagnostic.Create(RulesAnalyzer.ModelInfrastructure,
                context.Node.GetLocation(), symbol.ContainingType.Name));
        }
    }

    /// <summary>
    /// Detects stream constructors that implicitly open a file by path.
    /// </summary>
    /// <param name="creation">
    /// Object creation operation to inspect.
    /// </param>
    internal static bool OpensPath(IObjectCreationOperation creation) =>
        creation.Constructor?.Parameters.FirstOrDefault()?.Type.SpecialType == SpecialType.System_String
        && creation.Type?.ToDisplayString() is "System.IO.FileStream" or "System.IO.StreamReader"
            or "System.IO.StreamWriter" or "System.Xml.XPath.XPathDocument";

    private static bool OpensFile(IMethodSymbol method)
    {
        var owner = method.ContainingType.ToDisplayString();
        if (_xmlTypes.Contains(owner))
        {
            return _xmlFileMethods.Contains(method.Name)
                && method.Parameters.FirstOrDefault()?.Type.SpecialType == SpecialType.System_String;
        }
        if (owner is "System.IO.Compression.ZipFile" or "System.IO.Compression.ZipFileExtensions")
        {
            return method.Parameters.Any(parameter => parameter.Type.SpecialType == SpecialType.System_String
                && _archivePaths.Contains(parameter.Name));
        }
        return owner == "System.IO.MemoryMappedFiles.MemoryMappedFile" && method.Name == "CreateFromFile"
            && method.Parameters.FirstOrDefault()?.Type.SpecialType == SpecialType.System_String;
    }

    private static bool IsInfrastructure(INamedTypeSymbol type)
    {
        var scope = type.ContainingNamespace.ToDisplayString();
        return _providerScopes.Contains(scope) || _infrastructureTypes.Contains((scope, type.Name));
    }

    private static readonly StringComparison _pathComparison = Path.DirectorySeparatorChar == '\\'
        ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private static readonly ImmutableHashSet<string> _archivePaths = ImmutableHashSet.Create(StringComparer.Ordinal,
        "archiveFileName", "destinationDirectoryName", "sourceDirectoryName", "destinationArchiveFileName",
        "sourceArchiveFileName", "destinationFileName", "sourceFileName");

    private static readonly ImmutableHashSet<string> _xmlTypes = ImmutableHashSet.Create(StringComparer.Ordinal,
        "System.Xml.Linq.XDocument", "System.Xml.Linq.XElement", "System.Xml.XmlDocument",
        "System.Xml.XmlReader", "System.Xml.XmlWriter");

    private static readonly ImmutableHashSet<string> _xmlFileMethods = ImmutableHashSet.Create(StringComparer.Ordinal,
        "Load", "LoadAsync", "Create", "Save", "SaveAsync");

    private static readonly ImmutableHashSet<string> _providerScopes = ImmutableHashSet.Create(StringComparer.Ordinal,
        "System.Text.Json", "Microsoft.Extensions.AI", "OpenAI.Chat", "OpenAI.Embeddings");

    private static readonly ImmutableHashSet<(string Namespace, string Name)> _infrastructureTypes =
        ImmutableHashSet.Create(
            ("System", "Console"),
            ("System.IO", "BinaryReader"),
            ("System.IO", "BinaryWriter"),
            ("System.IO", "File"),
            ("System.IO", "Directory"),
            ("System.IO", "FileStream"),
            ("System.IO", "FileSystemInfo"),
            ("System.IO", "DriveInfo"),
            ("System.IO", "FileSystemWatcher"),
            ("System.IO", "RandomAccess"),
            ("System.Net.Sockets", "Socket"),
            ("System.Net.Sockets", "TcpClient"),
            ("System.Net.Sockets", "TcpListener"),
            ("System.Net.Sockets", "UdpClient"),
            ("System.Net.Sockets", "NetworkStream"),
            ("System.Net.Sockets", "SocketTaskExtensions"),
            ("System.Net.Http", "HttpClient"),
            ("System.Net.Http", "HttpMessageInvoker"),
            ("System.Net.Http", "IHttpClientFactory"),
            ("System.Net.Http.Json", "HttpClientJsonExtensions"),
            ("System.Net", "WebRequest"),
            ("System.Net", "WebClient"),
            ("System.Net", "Dns"),
            ("System.Net.WebSockets", "WebSocket"),
            ("System.Net.WebSockets", "ClientWebSocket"),
            ("System.Data.Common", "DbConnection"),
            ("System.Data.Common", "DbCommand"),
            ("System.Data.Common", "DbTransaction"),
            ("System.Data.Common", "DbDataSource"),
            ("System.Data", "IDbConnection"),
            ("System.Data", "IDbCommand"),
            ("System.Data", "IDbTransaction"),
            ("Microsoft.EntityFrameworkCore", "DbContext"),
            ("Microsoft.EntityFrameworkCore", "DbSet"));
}
