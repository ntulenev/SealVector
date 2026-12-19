using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace SealVector.Build;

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
            or "SealVector.Abstractions" or "SealVector.Logic" or "Playground.Sports"
            or "SealVector.Resolution" or "Playground"))
        {
            return;
        }
        if (project == "Playground.Routing")
        {
            start.RegisterSyntaxNodeAction(CheckRoute, Microsoft.CodeAnalysis.CSharp.SyntaxKind.IdentifierName);
        }

        start.RegisterOperationAction(context =>
        {
            var path = context.Operation.Syntax.SyntaxTree.FilePath;
            bool Inside(string folder) => path.StartsWith(Path.Combine(root, folder) + Path.DirectorySeparatorChar,
                _pathComparison);
            bool model = project is "SealVector" or
                "SealVector.Models" or "SealVector.Abstractions" or "SealVector.Transport"
                or "SealVector.Resolution.Contracts";
            bool workflow = project is "SealVector.Logic" or "Playground.Routing"
                || project == "Playground" && Inside("Search")
                || project is "Playground.Sports" or "SealVector.Resolution"
                    && (Inside("Matching") || Inside("Roster") || Inside("Competitions") || Inside("Experiments"));
            if (!model && !workflow)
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

    private static void CheckRoute(SyntaxNodeAnalysisContext context)
    {
        var symbol = context.SemanticModel.GetSymbolInfo(context.Node, context.CancellationToken).Symbol;
        if (symbol is INamedTypeSymbol type && type.ContainingNamespace.ToDisplayString() == "SealVector"
            && type.Name is "IVectorCatalog" or "IIndexLookup" or "ISnapshotStore" or "IEmbeddingProvider"
                or "IEmbeddingDirectory" or "VectorIndex" or "FlatIndex" or "Projection" or "Comparison")
        {
            context.ReportDiagnostic(Diagnostic.Create(RulesAnalyzer.RouteBoundary, context.Node.GetLocation(),
                type.Name));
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

    private static bool OpensFile(IMethodSymbol method) => method.ContainingType.ToDisplayString() switch
    {
        "System.Xml.Linq.XDocument" or "System.Xml.Linq.XElement" or "System.Xml.XmlDocument"
            or "System.Xml.XmlReader" or "System.Xml.XmlWriter" =>
            method.Name is "Load" or "LoadAsync" or "Create" or "Save" or "SaveAsync"
                && method.Parameters.FirstOrDefault()?.Type.SpecialType == SpecialType.System_String,
        "System.IO.Compression.ZipFile" or "System.IO.Compression.ZipFileExtensions" =>
            method.Parameters.Any(parameter => parameter.Type.SpecialType == SpecialType.System_String
                && parameter.Name is "archiveFileName" or "destinationDirectoryName" or "sourceDirectoryName"
                    or "destinationArchiveFileName" or "sourceArchiveFileName" or "destinationFileName"
                    or "sourceFileName"),
        "System.IO.MemoryMappedFiles.MemoryMappedFile" => method.Name == "CreateFromFile"
            && method.Parameters.FirstOrDefault()?.Type.SpecialType == SpecialType.System_String,
        _ => false
    };

    private static bool IsInfrastructure(INamedTypeSymbol type) => type.ContainingNamespace?.ToDisplayString() switch
    {
        "System.Text.Json" or "Microsoft.Extensions.AI" or "OpenAI.Chat" or "OpenAI.Embeddings" => true,
        "System.IO" => type.Name is "BinaryReader" or "BinaryWriter" or "File" or "Directory" or "FileStream"
            or "FileSystemInfo" or "DriveInfo" or "FileSystemWatcher" or "RandomAccess",
        "System.Net.Sockets" => type.Name is "Socket" or "TcpClient" or "TcpListener" or "UdpClient"
            or "NetworkStream" or "SocketTaskExtensions",
        "System.Net.Http" => type.Name is "HttpClient" or "HttpMessageInvoker" or "IHttpClientFactory",
        "System.Net.Http.Json" => type.Name == "HttpClientJsonExtensions",
        "System.Net" => type.Name is "WebRequest" or "WebClient" or "Dns",
        "System.Net.WebSockets" => type.Name is "WebSocket" or "ClientWebSocket",
        "System.Data.Common" => type.Name is "DbConnection" or "DbCommand" or "DbTransaction" or "DbDataSource",
        "System.Data" => type.Name is "IDbConnection" or "IDbCommand" or "IDbTransaction",
        "Microsoft.EntityFrameworkCore" => type.Name is "DbContext" or "DbSet",
        _ => false
    };

    private static readonly StringComparison _pathComparison = Path.DirectorySeparatorChar == '\\'
        ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
}
