using AgenteShop9.Catalogos;

namespace AgenteShop9.Testes;

/// <summary>Trava a v50 do catálogo real: cortes sem chamador e Tabela_01 obrigatório só nas 9 do índice de fotos.</summary>
public class CatalogoCandidatoV50Testes
{
    private static readonly string[] ComIndiceDeFotos =
    [
        "catalogo_cartoes", "catalogo_classes", "catalogo_subclasses", "catalogo_familias",
        "catalogo_inicio", "catalogo_opcoes_variacao", "catalogo_produtos_ids",
        "catalogo_produtos_ids_sem_vendas", "catalogo_relacionados",
    ];

    private static Catalogo Real => Catalogo.Analisar(Fixtures.CatalogoRealBytes);

    [Fact]
    public void Versao_e_50_com_46_operacoes()
    {
        var cat = Real;
        Assert.Equal(50, cat.VersaoCatalogo);
        Assert.Equal(46, cat.Operacoes!.Count);
    }

    [Fact]
    public void Operacoes_sem_chamador_foram_cortadas()
    {
        Assert.All(Fixtures.OperacoesCortadasV50, nome => Assert.DoesNotContain(nome, Real.Operacoes!.Keys));
    }

    [Fact]
    public void Tabela_01_e_obrigatorio_nas_9_operacoes_com_indice_de_fotos()
    {
        var operacoes = Real.Operacoes!;
        foreach (var nome in ComIndiceDeFotos)
            Assert.True(operacoes[nome].Parametros.Single(p => p.Nome == "Tabela_01").Obrigatorio, nome);
    }

    [Fact]
    public void Tabela_01_nao_e_obrigatorio_nas_demais_operacoes()
    {
        var demais = Real.Operacoes!.Where(o => !ComIndiceDeFotos.Contains(o.Key));
        foreach (var (nome, op) in demais)
            foreach (var p in op.Parametros.Where(p => p.Nome == "Tabela_01"))
                Assert.False(p.Obrigatorio, nome);
    }
}
