using DebtLens.Analysis.SymbolIds;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace DebtLens.Analysis.Tests.SymbolIds;

public class SymbolIdGeneratorTests
{
    [Fact]
    public void GetId_on_method_matches_roslyn_documentation_comment_id()
    {
        var compilation = Compile("""
            namespace Shop.Api;

            public class OrdersController
            {
                public string GetById(System.Guid id) => id.ToString();
            }
            """);

        var method = FindMethod(compilation, "OrdersController", "GetById");

        var id = SymbolIdGenerator.GetId(method);

        Assert.Equal("M:Shop.Api.OrdersController.GetById(System.Guid)", id);
    }

    [Fact]
    public void GetId_on_type_starts_with_T_prefix()
    {
        var compilation = Compile("""
            namespace Shop.Core;

            public interface IOrderService
            {
            }
            """);

        var type = compilation.GetTypeByMetadataName("Shop.Core.IOrderService")!;

        Assert.Equal("T:Shop.Core.IOrderService", SymbolIdGenerator.GetId(type));
    }

    [Fact]
    public void GetProjectId_uses_PRJ_prefix()
    {
        Assert.Equal("PRJ:Shop.Api", SymbolIdGenerator.GetProjectId("Shop.Api"));
    }

    [Fact]
    public void GetPackageId_uses_PKG_prefix()
    {
        Assert.Equal("PKG:Newtonsoft.Json", SymbolIdGenerator.GetPackageId("Newtonsoft.Json"));
    }

    [Fact]
    public void GetLambdaId_appends_ordinal_after_hash_lambda()
    {
        Assert.Equal("M:Shop.Api.OrdersController.GetById(System.Guid)#lambda1", SymbolIdGenerator.GetLambdaId("M:Shop.Api.OrdersController.GetById(System.Guid)", 1));
    }

    [Fact]
    public void GetLocalFunctionId_appends_hash_local_colon_name()
    {
        Assert.Equal("M:...#local:Validate", SymbolIdGenerator.GetLocalFunctionId("M:...", "Validate"));
    }

    [Fact]
    public void GetMinimalApiHandlerId_follows_program_hash_endpoint_pattern()
    {
        Assert.Equal("M:Program#endpoint:GET:/api/orders/{id}", SymbolIdGenerator.GetMinimalApiHandlerId("GET", "/api/orders/{id}"));
    }

    [Fact]
    public void TopLevelMainId_is_the_fixed_synthesized_main_id()
    {
        Assert.Equal("M:Program.<Main>$", SymbolIdGenerator.TopLevelMainId);
    }

    [Fact]
    public void GetBranchId_is_B_prefixed_method_id_hash_ordinal()
    {
        Assert.Equal("B:M:Shop.Api.OrdersController.GetById(System.Guid)#1", SymbolIdGenerator.GetBranchId("M:Shop.Api.OrdersController.GetById(System.Guid)", 1));
    }

    [Fact]
    public void Ids_never_contain_file_paths_or_line_numbers()
    {
        // Skill §4: forbidden in ID. Spot-check the composition rules produce no digits-after-colon
        // patterns resembling "file:line" and no path separators.
        var id = SymbolIdGenerator.GetLambdaId("M:Shop.Api.OrdersController.GetById(System.Guid)", 3);

        Assert.DoesNotContain('/', id);
        Assert.DoesNotContain('\\', id);
    }

    private static CSharpCompilation Compile(string source)
    {
        var tree = CSharpSyntaxTree.ParseText(source);
        var references = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => !a.IsDynamic && !string.IsNullOrEmpty(a.Location))
            .Select(a => MetadataReference.CreateFromFile(a.Location))
            .Cast<MetadataReference>()
            .ToList();

        return CSharpCompilation.Create("Snippet", [tree], references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }

    private static IMethodSymbol FindMethod(CSharpCompilation compilation, string typeName, string methodName)
    {
        var type = compilation.Assembly.GlobalNamespace.GetNamespaceMembers()
            .SelectMany(FlattenNamespaces)
            .SelectMany(ns => ns.GetTypeMembers())
            .Single(t => t.Name == typeName);

        return type.GetMembers(methodName).OfType<IMethodSymbol>().Single();
    }

    private static IEnumerable<INamespaceSymbol> FlattenNamespaces(INamespaceSymbol ns)
    {
        yield return ns;
        foreach (var child in ns.GetNamespaceMembers().SelectMany(FlattenNamespaces))
        {
            yield return child;
        }
    }
}
