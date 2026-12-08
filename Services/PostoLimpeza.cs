using System;
using System.Collections.Generic;
using System.Linq;
using Limpador_USB.Models;

namespace Limpador_USB.Services;

public enum EstadoPosto { Aguardando, VariosDiscos, Detectado, Contagem, Limpando, Concluido, Erro, Ignorado }

// Sem relógio nem E/S: a janela entrega eventos e executa os efeitos.
public sealed class PostoLimpeza
{
    private readonly HashSet<string> _tratados = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _ausencias = new(StringComparer.Ordinal);
    private int _pollsVaziosErro;
    private UsbDisk? _ultimoUnico;
    public EstadoPosto Estado { get; private set; } = EstadoPosto.Aguardando;
    public UsbDisk? Disco { get; private set; }
    public string? IdentidadeCapturada { get; private set; }
    public int NumeroCapturado { get; private set; }
    public int SegundosRestantes { get; private set; }
    public bool Automatico { get; private set; }
    public bool OperacaoAutomatica { get; private set; }
    public string Erro { get; private set; } = string.Empty;

    public void DefinirAutomatico(bool ligado)
    {
        Automatico = ligado;
        if (!ligado && Estado == EstadoPosto.Contagem)
        {
            Estado = EstadoPosto.Detectado;
            OperacaoAutomatica = false;
        }
        else if (ligado && Estado == EstadoPosto.Detectado && Disco?.ElegivelAutomatico == true)
        {
            Estado = EstadoPosto.Contagem;
            OperacaoAutomatica = true;
            SegundosRestantes = 5;
        }
    }

    public void ReceberPoll(IReadOnlyList<UsbDisk> discos)
    {
        if (Estado == EstadoPosto.Limpando) return;
        var elegiveis = discos.Where(DiskService.IsDiskEligible).ToList();
        var presentes = elegiveis.Select(d => d.Identidade).ToHashSet(StringComparer.Ordinal);
        foreach (var id in _tratados.ToArray())
        {
            if (presentes.Contains(id)) _ausencias[id] = 0;
            else if ((_ausencias[id] = _ausencias.GetValueOrDefault(id) + 1) >= 2)
            {
                _tratados.Remove(id);
                _ausencias.Remove(id);
            }
        }
        _ultimoUnico = elegiveis.Count == 1 ? elegiveis[0] : null;
        if (Estado == EstadoPosto.Erro)
        {
            _pollsVaziosErro = elegiveis.Count == 0 ? _pollsVaziosErro + 1 : 0;
            if (_pollsVaziosErro < 2) return;
            Estado = EstadoPosto.Aguardando;
            Disco = null;
            IdentidadeCapturada = null;
            Erro = string.Empty;
            return;
        }
        if (elegiveis.Count != 1)
        {
            Disco = null;
            IdentidadeCapturada = null;
            Estado = elegiveis.Count == 0 ? EstadoPosto.Aguardando : EstadoPosto.VariosDiscos;
            return;
        }

        var atual = elegiveis[0];
        if (Estado == EstadoPosto.Contagem &&
            (atual.Number != NumeroCapturado || atual.Identidade != IdentidadeCapturada))
        {
            Disco = null;
            IdentidadeCapturada = null;
            Estado = EstadoPosto.Aguardando;
            return;
        }
        if (Estado == EstadoPosto.Contagem && !atual.ElegivelAutomatico)
        {
            Disco = atual;
            Estado = EstadoPosto.Detectado;
            OperacaoAutomatica = false;
            return;
        }
        if (Estado == EstadoPosto.Contagem) return;
        if (Estado is EstadoPosto.Concluido or EstadoPosto.Ignorado)
        {
            if (atual.Number == NumeroCapturado && atual.Identidade == IdentidadeCapturada)
            {
                Disco = atual;
                return;
            }
        }
        if (_tratados.Contains(atual.Identidade))
        {
            Disco = atual;
            IdentidadeCapturada = atual.Identidade;
            NumeroCapturado = atual.Number;
            Estado = EstadoPosto.Ignorado;
            return;
        }
        if (Estado == EstadoPosto.Detectado && atual.Number == NumeroCapturado && atual.Identidade == IdentidadeCapturada)
        {
            Disco = atual;
            return;
        }
        Disco = atual;
        IdentidadeCapturada = atual.Identidade;
        NumeroCapturado = atual.Number;
        OperacaoAutomatica = Automatico && atual.ElegivelAutomatico;
        SegundosRestantes = 5;
        Estado = OperacaoAutomatica ? EstadoPosto.Contagem : EstadoPosto.Detectado;
    }

    public bool LimparManual()
    {
        if (Estado != EstadoPosto.Detectado || Disco == null) return false;
        OperacaoAutomatica = false;
        Estado = EstadoPosto.Limpando;
        return true;
    }

    public bool Tique()
    {
        if (Estado != EstadoPosto.Contagem) return false;
        if (--SegundosRestantes > 0) return false;
        Estado = EstadoPosto.Limpando;
        return true;
    }

    public void CancelarContagem()
    {
        if (Estado != EstadoPosto.Contagem) return;
        Estado = EstadoPosto.Ignorado;
        if (IdentidadeCapturada != null) _tratados.Add(IdentidadeCapturada);
    }

    public void NaoLimpar()
    {
        if (Estado != EstadoPosto.Detectado) return;
        Estado = EstadoPosto.Ignorado;
        if (IdentidadeCapturada != null) _tratados.Add(IdentidadeCapturada);
    }

    public bool Revalidar(IReadOnlyList<UsbDisk> discos)
    {
        var elegiveis = discos.Where(DiskService.IsDiskEligible).ToList();
        return Estado == EstadoPosto.Limpando && elegiveis.Count == 1 &&
            elegiveis[0].Number == NumeroCapturado && elegiveis[0].Identidade == IdentidadeCapturada &&
            (!OperacaoAutomatica || elegiveis[0].ElegivelAutomatico);
    }

    public void Finalizar(bool sucesso, string erro = "")
    {
        if (Estado != EstadoPosto.Limpando) return;
        Estado = sucesso ? EstadoPosto.Concluido : EstadoPosto.Erro;
        Erro = erro;
        if (sucesso && IdentidadeCapturada != null) _tratados.Add(IdentidadeCapturada);
    }

    public void TentarDeNovo()
    {
        if (Estado != EstadoPosto.Erro) return;
        Disco = _ultimoUnico;
        IdentidadeCapturada = Disco?.Identidade;
        NumeroCapturado = Disco?.Number ?? 0;
        Estado = Disco == null ? EstadoPosto.Aguardando : EstadoPosto.Detectado;
        OperacaoAutomatica = false;
        Erro = string.Empty;
        _pollsVaziosErro = 0;
    }

    // Somente a fonte falsa de demonstração chama este método; não há E/S.
    public void MostrarDemonstracao(EstadoPosto estado, UsbDisk? disco, string erro = "")
    {
        Estado = estado;
        Disco = disco;
        IdentidadeCapturada = disco?.Identidade;
        NumeroCapturado = disco?.Number ?? 0;
        SegundosRestantes = 5;
        Erro = erro;
    }
    public void DefinirSegundosDemonstracao(int segundos) => SegundosRestantes = segundos;
}
