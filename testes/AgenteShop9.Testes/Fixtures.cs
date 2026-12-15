namespace AgenteShop9.Testes;

/// <summary>Acesso ao catálogo de exemplo já assinado (testes/fixtures/).</summary>
internal static class Fixtures
{
    private static string Dir => Path.Combine(AppContext.BaseDirectory, "fixtures");

    public static byte[] CatalogoBytes => File.ReadAllBytes(Path.Combine(Dir, "catalogo.json"));
    public static string CatalogoMinisig => File.ReadAllText(Path.Combine(Dir, "catalogo.json.minisig"));

    /// <summary>O catalogo real da servidor piloto (catalogo/catalogo.json), com listar_produtos_estoque.</summary>
    /// <summary>Operacoes cortadas na v50 (sem chamador); candidatos antigos ainda as trazem.</summary>
    public static readonly string[] OperacoesCortadasV50 =
        ["catalogo_fotos_meta_lote", "listar_produtos_estoque", "saida_com_classificacao_pis_cofins_por_periodo"];

    public static byte[] CatalogoRealBytes => File.ReadAllBytes(Path.Combine(Dir, "catalogo-real.json"));
}
