using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace SealVector.Rules;

/// <summary>
/// Checks every handwritten type and public or internal member, regardless of the containing type.
/// </summary>
internal static class DocumentationRules
{
    /// <summary>
    /// Registers documentation coverage, parameter and layout checks for handwritten declarations.
    /// </summary>
    /// <param name="start">
    /// Registration context for the current compilation.
    /// </param>
    internal static void Register(CompilationStartAnalysisContext start)
    {
        start.RegisterSyntaxTreeAction(CheckLayouts);
        start.RegisterSyntaxNodeAction(Check, SyntaxKind.ClassDeclaration, SyntaxKind.StructDeclaration,
            SyntaxKind.RecordDeclaration, SyntaxKind.RecordStructDeclaration, SyntaxKind.InterfaceDeclaration,
            SyntaxKind.EnumDeclaration, SyntaxKind.DelegateDeclaration, SyntaxKind.MethodDeclaration,
            SyntaxKind.ConstructorDeclaration, SyntaxKind.OperatorDeclaration, SyntaxKind.ConversionOperatorDeclaration,
            SyntaxKind.IndexerDeclaration, SyntaxKind.DestructorDeclaration, SyntaxKind.LocalFunctionStatement,
            SyntaxKind.PropertyDeclaration, SyntaxKind.EventDeclaration, SyntaxKind.EnumMemberDeclaration,
            SyntaxKind.FieldDeclaration, SyntaxKind.EventFieldDeclaration);
    }

    private static void Check(SyntaxNodeAnalysisContext context)
    {
        var node = context.Node;
        // A field declaration owns the shared comment, but each variable declares a distinct symbol.
        if (node is BaseFieldDeclarationSyntax field)
        {
            foreach (var variable in field.Declaration.Variables)
            {
                CheckContract(context, node, variable);
            }
            return;
        }

        CheckContract(context, node, node);
    }

    private static void CheckContract(SyntaxNodeAnalysisContext context, SyntaxNode node, SyntaxNode declaration)
    {
        var symbol = context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken);
        var doc = node.GetLeadingTrivia().Select(t => t.GetStructure())
            .OfType<DocumentationCommentTriviaSyntax>().LastOrDefault();
        bool required = symbol is INamedTypeSymbol ||
            symbol?.DeclaredAccessibility is Accessibility.Public or Accessibility.Internal
                or Accessibility.ProtectedOrInternal;
        if (symbol is null || (!required && doc is null))
        {
            return;
        }

        var location = symbol.Locations.FirstOrDefault();
        if (doc is null)
        {
            context.ReportDiagnostic(Diagnostic.Create(RulesAnalyzer.Summary, location, symbol.Name));
            return;
        }

        bool inherits = doc.Content.OfType<XmlEmptyElementSyntax>().Any(e => e.Name.LocalName.ValueText == "inheritdoc")
            && HasInheritedContract(symbol);
        if (inherits && symbol is not INamedTypeSymbol)
        {
            return;
        }

        // A type can inherit its description, but its primary constructor declares its own parameters.
        var elements = doc.Content.OfType<XmlElementSyntax>().ToArray();
        if (!inherits && !elements.Any(e => e.StartTag.Name.LocalName.ValueText == "summary" && HasContent(e, context)))
        {
            context.ReportDiagnostic(Diagnostic.Create(RulesAnalyzer.Summary, location, symbol.Name));
        }

        var parameterList = node.ChildNodes().OfType<BaseParameterListSyntax>().FirstOrDefault();
        foreach (var parameter in parameterList?.Parameters ?? default)
        {
            string name = parameter.Identifier.ValueText;
            if (elements.Count(e => e.StartTag.Name.LocalName.ValueText == "param" && HasContent(e, context)
                && e.StartTag.Attributes.OfType<XmlNameAttributeSyntax>()
                    .Any(a => a.Identifier.Identifier.ValueText == name)) != 1)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    RulesAnalyzer.Parameters, parameter.GetLocation(), name));
            }
        }
    }

    private static bool HasInheritedContract(ISymbol symbol)
    {
        if (symbol.IsOverride || symbol is INamedTypeSymbol type
            && (type.AllInterfaces.Length > 0 || type.BaseType?.SpecialType == SpecialType.None))
        {
            return true;
        }

        var owner = symbol.ContainingType;
        return owner is not null && owner.AllInterfaces.SelectMany(i => i.GetMembers())
            .Any(m => SymbolEqualityComparer.Default.Equals(owner.FindImplementationForInterfaceMember(m), symbol));
    }

    private static bool HasContent(XmlElementSyntax element, SyntaxNodeAnalysisContext context) =>
        element.Content.Any(child => child switch
        {
            XmlTextSyntax text => text.TextTokens.Any(t => IsDescription(t.ValueText)),
            XmlCDataSectionSyntax data => data.TextTokens.Any(t => IsDescription(t.ValueText)),
            XmlElementSyntax nested => HasContent(nested, context),
            XmlEmptyElementSyntax reference => DescribesSymbol(reference, context),
            _ => false
        });

    private static bool DescribesSymbol(XmlEmptyElementSyntax reference, SyntaxNodeAnalysisContext context)
    {
        string tag = reference.Name.LocalName.ValueText;
        if (tag is "paramref" or "typeparamref")
        {
            return reference.Attributes.OfType<XmlNameAttributeSyntax>()
                .Any(attribute => IsDescription(attribute.Identifier.Identifier.ValueText));
        }
        if (tag is not ("see" or "seealso"))
        {
            return false;
        }
        return reference.Attributes.OfType<XmlCrefAttributeSyntax>().Any(attribute =>
            context.SemanticModel.GetSymbolInfo(attribute.Cref, context.CancellationToken).Symbol is not null)
            || reference.Attributes.OfType<XmlTextAttributeSyntax>().Any(attribute =>
                attribute.Name.LocalName.ValueText is "langword" or "href"
                && attribute.TextTokens.Any(t => IsDescription(t.ValueText)));
    }

    private static bool IsDescription(string value) =>
        value.Trim().TrimEnd(_punctuation).ToUpperInvariant() is not ("" or "TODO" or "TBD" or "FIXME");

    private static void CheckLayouts(SyntaxTreeAnalysisContext context)
    {
        var root = context.Tree.GetRoot(context.CancellationToken);
        var source = context.Tree.GetText(context.CancellationToken);
        foreach (var trivia in root.DescendantTrivia())
        {
            if (trivia.HasStructure && trivia.GetStructure() is DocumentationCommentTriviaSyntax doc)
            {
                CheckLayout(context, source, doc);
            }
        }
    }

    private static void CheckLayout(SyntaxTreeAnalysisContext context, SourceText source,
        DocumentationCommentTriviaSyntax doc)
    {
        var declaration = source.Lines.GetLinePosition(doc.ParentTrivia.Token.SpanStart);
        int first = source.Lines.GetLinePosition(doc.FullSpan.Start).Line;
        int last = source.Lines.GetLinePosition(doc.FullSpan.End - 1).Line;
        bool invalid = false;
        for (int i = first; i <= last; i++)
        {
            string line = source.Lines[i].ToString();
            invalid |= line.IndexOf("///", StringComparison.Ordinal) != declaration.Character;
        }

        foreach (var element in doc.DescendantNodes().OfType<XmlElementSyntax>())
        {
            var open = source.Lines.GetLineFromPosition(element.StartTag.SpanStart);
            var close = source.Lines.GetLineFromPosition(element.EndTag.SpanStart);
            invalid |= open.LineNumber == close.LineNumber
                || CommentText(open) != element.StartTag.ToString()
                || CommentText(close) != element.EndTag.ToString();
        }

        if (invalid)
        {
            context.ReportDiagnostic(Diagnostic.Create(RulesAnalyzer.Layout, doc.GetLocation()));
        }
    }

    private static string CommentText(TextLine line)
    {
        string text = line.ToString().TrimStart();
        return text.StartsWith("///", StringComparison.Ordinal) ? text.Substring(COMMENT_PREFIX_LENGTH).Trim() : text;
    }

    private const int COMMENT_PREFIX_LENGTH = 3;
    private static readonly char[] _punctuation = ['.', ':', '!', '?'];
}
