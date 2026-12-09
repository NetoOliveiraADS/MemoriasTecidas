using System;
using System.Collections.Generic;
using UnityEngine;

namespace MemoriasTecidas.MundoV2
{
    public sealed partial class MTMJogo
    {
        // Compatibilidade com o módulo Vida V22. A renderização passa a ter uma única entrada.
        private GUIStyle tituloUI, textoUI, pequenoUI, centroUI;
        private bool interfaceVisivel = true, mostrarObjetivoTecido = true;
        private Color tinta, ouro, algodaoUI, papelUI, terracotaUI, folhaUI, textoPapelUI, profundoUI;
        private readonly Dictionary<int, GUIStyle> estilosTecido = new Dictionary<int, GUIStyle>();
        private readonly Dictionary<Vector2Int, Texture2D> linhasTecido = new Dictionary<Vector2Int, Texture2D>();
        private Texture2D circuloTecido;
        private Vector2 rolagemBolsa, rolagemMapa, rolagemLista, rolagemDetalhe, rolagemDialogo;
        private string itemSelecionado = "algodao", abaBolsa = "todos", abaCaderno = "missoes";
        private string pessoaSelecionada = "", memoriaSelecionada = "", ultimaFalaTecido = "";
        private string destinoGuiadoTecido = "";
        private int filtroMapa;
        private bool mapaEmCartoes;
        private string buscaBolsa = "";
        private bool somenteItensNaBolsa = true, buscaBolsaEmFoco;
        private readonly MTMIconesTecido arteTecida = new MTMIconesTecido();
        private static Color CorTecido(string hex, Color padrao)
        {
            Color c;
            return !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out c) ? c : padrao;
        }

        private void Estilos()
        {
            if (tituloUI != null)
                return;
            AplicarTemaAreiaUI();
            tituloUI = EstiloTecido(28, true, TextAnchor.UpperLeft);
            CorTextoUI(tituloUI, acentoTextoUI);
            textoUI = EstiloTecido(20, false, TextAnchor.UpperLeft);
            CorTextoUI(textoUI, textoSuperficieUI);
            pequenoUI = EstiloTecido(16, false, TextAnchor.UpperLeft);
            CorTextoUI(pequenoUI, textoSuperficieUI);
            centroUI = EstiloTecido(16, false, TextAnchor.MiddleCenter);
            CorTextoUI(centroUI, textoPapelUI);
            if (circuloTecido != null)
                return;
            circuloTecido = new Texture2D(48, 48, TextureFormat.RGBA32, false)
            {
                name = "MT_Circulo_UI",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            var pixels = new Color[48 * 48];
            for (int y = 0; y < 48; y++)
                for (int x = 0; x < 48; x++)
                    pixels[y * 48 + x] = new Color(1, 1, 1, Mathf.Clamp01(24f - Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(24, 24))));
            circuloTecido.SetPixels(pixels);
            circuloTecido.Apply(false, true);
        }

        private GUIStyle EstiloTecido(int tamanho, bool negrito, TextAnchor alinhamento)
        {
            tamanho = Mathf.Max(12, tamanho);
            int chave = tamanho * 100 + (negrito ? 50 : 0) + (int)alinhamento;
            GUIStyle estilo;
            if (!estilosTecido.TryGetValue(chave, out estilo))
            {
                estilo = new GUIStyle(GUI.skin.label)
                {
                    fontSize = tamanho,
                    fontStyle = negrito ? FontStyle.Bold : FontStyle.Normal,
                    alignment = alinhamento,
                    wordWrap = true,
                    richText = false,
                    padding = new RectOffset(0, 0, 0, 0),
                    margin = new RectOffset(0, 0, 0, 0)
                };
                Font fonte = negrito ? fonteForteUI : fonteLeituraUI;
                if (fonte != null)
                {
                    estilo.font = fonte;
                    estilo.fontStyle = FontStyle.Normal;
                }

                CorTextoUI(estilo, textoPapelUI);
                estilosTecido.Add(chave, estilo);
            }

            return estilo;
        }

        // IMGUI pode usar hover/active mesmo em Labels. Nunca herdar o branco da skin.
        public static void CorTextoUI(GUIStyle estilo, Color cor)
        {
            estilo.normal.textColor = estilo.hover.textColor = estilo.active.textColor = estilo.focused.textColor = cor;
            estilo.onNormal.textColor = estilo.onHover.textColor = estilo.onActive.textColor = estilo.onFocused.textColor = cor;
        }

        private void TextoTecido(Rect r, string texto, int tamanho, Color cor, bool negrito = false, TextAnchor alinhamento = TextAnchor.UpperLeft)
        {
            var e = EstiloTecido(tamanho, negrito, alinhamento);
            if (cor == terracotaUI)
                cor = acentoTextoUI;
            r.height = Mathf.Max(r.height, e.fontSize * 1.25f);
            CorTextoUI(e, cor);
            GUI.Label(r, TextoParaControle(texto) ?? "", e);
        }

        private float AlturaTecido(string texto, float largura, int tamanho)
        {
            return EstiloTecido(tamanho, false, TextAnchor.UpperLeft).CalcHeight(new GUIContent(texto ?? ""), largura);
        }

        private static void Fundo(Rect r, Color c)
        {
            Color anterior = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = anterior;
        }

        private static Color AlfaTecido(Color c, float alpha)
        {
            c.a = alpha;
            return c;
        }

        private void CirculoTecido(Rect r, Color cor)
        {
            Color antiga = GUI.color;
            GUI.color = cor;
            GUI.DrawTexture(r, circuloTecido);
            GUI.color = antiga;
        }

        private void Linha(Vector2 a, Vector2 b, Color cor)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            Vector2 d = b - a;
            if (d.sqrMagnitude < .0001f)
                return;
            if (Mathf.Abs(d.y) < .01f)
            {
                Fundo(new Rect(Mathf.Min(a.x, b.x), a.y - 1f, Mathf.Abs(d.x), 2f), cor);
                return;
            }

            if (Mathf.Abs(d.x) < .01f)
            {
                Fundo(new Rect(a.x - 1f, Mathf.Min(a.y, b.y), 2f, Mathf.Abs(d.y)), cor);
                return;
            }

            // Desenha a linha dentro de uma textura local, sem girar GUI.matrix.
            // Assim a escala 4K e o recorte das listas continuam a cargo do IMGUI.
            if (d.x < 0f)
            {
                Vector2 troca = a;
                a = b;
                b = troca;
                d = b - a;
            }

            var chave = new Vector2Int(Mathf.RoundToInt(d.x * 4f), Mathf.RoundToInt(d.y * 4f));
            Vector2 delta = new Vector2(chave.x * .25f, chave.y * .25f);
            if (delta.sqrMagnitude < .0001f)
                return;
            Vector2 inicio = new Vector2(2f + Mathf.Max(0f, -delta.x), 2f + Mathf.Max(0f, -delta.y));
            Texture2D textura;
            if (!linhasTecido.TryGetValue(chave, out textura))
            {
                int largura = Mathf.CeilToInt(Mathf.Abs(delta.x)) + 4, altura = Mathf.CeilToInt(Mathf.Abs(delta.y)) + 4;
                textura = new Texture2D(largura, altura, TextureFormat.RGBA32, false)
                {
                    name = "MT_Linha_UI",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.DontSave
                };
                var pixels = new Color32[largura * altura];
                float comprimento2 = delta.sqrMagnitude;
                for (int y = 0; y < altura; y++)
                    for (int x = 0; x < largura; x++)
                    {
                        Vector2 p = new Vector2(x + .5f, y + .5f);
                        float t = Mathf.Clamp01(Vector2.Dot(p - inicio, delta) / comprimento2);
                        float alpha = Mathf.Clamp01(1.5f - Vector2.Distance(p, inicio + t * delta));
                        // Texture2D começa embaixo; as coordenadas da GUI começam em cima.
                        pixels[(altura - 1 - y) * largura + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                    }

                textura.SetPixels32(pixels);
                textura.Apply(false, true);
                linhasTecido.Add(chave, textura);
            }

            Color antiga = GUI.color;
            try
            {
                GUI.color = cor;
                GUI.DrawTexture(new Rect(a.x - inicio.x, a.y - inicio.y, textura.width, textura.height), textura, ScaleMode.StretchToFill, true);
            }
            finally
            {
                GUI.color = antiga;
            }
        }

        private void BordaTecido(Rect r, Color cor, float largura = 1f)
        {
            Fundo(new Rect(r.x, r.y, r.width, largura), cor);
            Fundo(new Rect(r.x, r.yMax - largura, r.width, largura), cor);
            Fundo(new Rect(r.x, r.y, largura, r.height), cor);
            Fundo(new Rect(r.xMax - largura, r.y, largura, r.height), cor);
        }

        private void CosturaTecido(Rect r, Color cor)
        {
            for (float x = r.x + 10; x < r.xMax - 10; x += 12)
            {
                Fundo(new Rect(x, r.y + 8, 5, 1), cor);
                Fundo(new Rect(x, r.yMax - 9, 5, 1), cor);
            }

            for (float y = r.y + 18; y < r.yMax - 17; y += 12)
            {
                Fundo(new Rect(r.x + 8, y, 1, 5), cor);
                Fundo(new Rect(r.xMax - 9, y, 1, 5), cor);
            }
        }

        // Painel no mesmo tecido do HUD: sombra, contorno dourado fino, cantos arredondados e, se pedido, costura.
        private void PainelTecido(Rect r, Color fundo, bool costura = true)
        {
            ArredondadoHUD(new Rect(r.x, r.y + 4, r.width, r.height), new Color(0, 0, 0, .35f));
            ArredondadoHUD(r, AlfaTecido(ouro, contrasteUI ? .9f : .45f));
            ArredondadoHUD(new Rect(r.x + 1, r.y + 1, r.width - 2, r.height - 2), fundo);
            if (!costura || r.width < 60 || r.height < 40)
                return;
            Color ponto = AlfaTecido(ouro, .22f);
            TracoHUD(new Rect(r.x + 10, r.y + 5, r.width - 20, 1), ponto, false);
            TracoHUD(new Rect(r.x + 10, r.yMax - 6, r.width - 20, 1), ponto, false);
            TracoHUD(new Rect(r.x + 5, r.y + 10, 1, r.height - 20), ponto, true);
            TracoHUD(new Rect(r.xMax - 6, r.y + 10, 1, r.height - 20), ponto, true);
        }

        private void TramaFaixa(Rect r)
        {
            Fundo(r, terracotaUI);
            for (float x = r.x + 5; x < r.xMax - 14; x += 18)
            {
                Linha(new Vector2(x, r.y + 1), new Vector2(x + 9, r.yMax - 1), ouro);
                Linha(new Vector2(x, r.yMax - 1), new Vector2(x + 9, r.y + 1), AlfaTecido(claroUI, .7f));
            }
        }

        private bool BotaoTecido(Rect r, string texto, bool destaque = false, bool habilitado = true)
        {
            string chave = "botao:" + r.x + ":" + r.y + ":" + r.width;
            bool antes = GUI.enabled, interativo = antes && habilitado;
            int estadoAcao = EstadoAcaoUI(r, chave, interativo);
            Color fundo = FundoAcaoUI(destaque, interativo, estadoAcao);
            Color textoAcao = interativo ? claroUI : textoDesativadoUI;
            // Desabilitado tem sua própria paleta legível; GUI.enabled só governa a ação.
            GUI.enabled = true;
            // Botão arredondado: o principal em terracota com degrau, os demais em tecido com contorno dourado fino.
            if (destaque && interativo)
            {
                ArredondadoHUD(new Rect(r.x, r.y + 3, r.width, r.height), new Color(0, 0, 0, .35f));
                ArredondadoHUD(r, fundo);
            }
            else
            {
                ArredondadoHUD(r, AlfaTecido(ouro, interativo ? (estadoAcao > 0 ? .75f : .32f) : .12f));
                ArredondadoHUD(new Rect(r.x + 1, r.y + 1, r.width - 2, r.height - 2), fundo);
            }

            TextoTecido(new Rect(r.x + 12, r.y + 4, r.width - 24, r.height - 8), texto, 16, textoAcao, true, TextAnchor.MiddleCenter);
            GUI.enabled = interativo;
            bool clicou = AcaoTecido(r, chave);
            if (clicou)
                TocarSom("ui_clique", destaque ? .8f : .6f, .03f);
            GUI.enabled = antes;
            return clicou;
        }

        private bool AbaTecido(Rect r, string texto, bool ativa, bool escura = false)
        {
            string chave = "aba:" + texto;
            int estadoAcao = EstadoAcaoUI(r, chave, GUI.enabled);
            if (ativa || estadoAcao > 0)
                ArredondadoHUD(r, FundoAcaoUI(false, GUI.enabled, ativa ? 0 : estadoAcao));
            if (ativa)
                Fundo(new Rect(r.x + 8, r.yMax - 3, r.width - 16, 3), ouro);
            TextoTecido(r, texto, 16, ativa ? claroUI : AlfaTecido(claroUI, .72f), ativa, TextAnchor.MiddleCenter);
            bool trocou = AcaoTecido(r, chave);
            if (trocou)
                TocarSom("ui_clique", .5f, .03f);
            return trocou;
        }

        private void BarraTecido(Rect r, float valor, Color cor)
        {
            Fundo(r, AlfaTecido(cor, .18f));
            Fundo(new Rect(r.x, r.y, r.width * Mathf.Clamp01(valor), r.height), cor);
        }

        private void IconeTecido(string id, Rect r, Color cor)
        {
            var item = tramaTecida == null || tramaTecida.itens == null ? null : Array.Find(tramaTecida.itens, i => i.id == id);
            string nome = item != null && !string.IsNullOrEmpty(item.icone) ? item.icone : id;
            Color anterior = GUI.color;
            GUI.color = cor;
            GUI.DrawTexture(r, arteTecida.Obter(nome), ScaleMode.ScaleToFit, true);
            GUI.color = anterior;
        }

        private void OnGUI()
        {
            SoltarArrastoPrimeiroFioSeInativo();
            if (!string.IsNullOrEmpty(erroFatalUI))
            {
                ErroFatalUI();
                return;
            }

            if (!pronto || atual == null || cameraDoMapa == null)
                return;
            // Interface oculta (F1 ou o botão): fica só o botão de mostrar de novo.
            bool oculta = !interfaceVisivel && !Bloqueado;
            if (oculta && (inicioAbertoUI || painel.Length > 0 || falas != null))
                return;
            if (painel != "bolsa")
                buscaBolsaEmFoco = false;
            Estilos();
            if (vidaV22 == null)
                vidaV22 = GetComponent<MTMVidaV22>();
            Matrix4x4 matriz = GUI.matrix;
            Color cor = GUI.color, conteudo = GUI.contentColor;
            bool habilitado = GUI.enabled;
            Rect px = cameraDoMapa.pixelRect;
            float escala = Mathf.Min(px.width / 1280f, px.height / 720f);
            if (escala <= 0)
                return;
            GUI.matrix = Matrix4x4.identity;
            if (inicioAbertoUI)
                Fundo(new Rect(0, 0, Screen.width, Screen.height), profundoUI);
            GUI.matrix = Matrix4x4.TRS(new Vector3(px.x + (px.width - 1280f * escala) * .5f, Screen.height - px.yMax + (px.height - 720f * escala) * .5f, 0), Quaternion.identity, Vector3.one * escala);
            GUI.color = GUI.contentColor = Color.white;
            try
            {
                if ((painel != "mapaCidade" && painel != "mapa") || !possuiFoco)
                    SoltarArrastoMapaUI();
                if (painel != "mapa")
                    mapaGuiaAbertoUI = false;
                IniciarFocoUI();
                PrepararRolagemUI();
                if (!inicioAbertoUI)
                    VinhetaUI();
                if (oculta)
                    BotaoMostrarHUD();
                else if (inicioAbertoUI && painel.Length == 0)
                    InicioUI();
                else if (falas != null)
                    DialogoUI();
                else if (painel.Length > 0)
                    PainelUI();
                else
                    HUDCompacta();
                PassagemUI();
                FinalizarFocoUI();
            }
            finally
            {
                GUI.matrix = matriz;
                GUI.color = cor;
                GUI.contentColor = conteudo;
                GUI.enabled = habilitado;
            }
        }

        private bool JanelaTecido(string titulo, string subtitulo)
        {
            Fundo(new Rect(0, 0, 1280, 720), new Color(.05f, .04f, .03f, .78f));
            PainelTecido(new Rect(28, 32, 1224, 656), algodaoUI, false);
            ArredondadoHUD(new Rect(29, 33, 1222, 60), tinta);
            Fundo(new Rect(29, 60, 1222, 120), tinta);
            LosangoCompacta(new Rect(58, 52, 12, 12), ouro);
            TextoTecido(new Rect(78, 49, 840, 22), "SUA JORNADA", 12, acentoTextoUI, true);
            TituloEditorial(new Rect(56, 79, 840, 48), titulo, 32, textoSuperficieUI);
            if (BotaoTecido(new Rect(1072, 62, 146, 42), "Voltar · " + TeclaAtual("Esc")))
            {
                VoltarInterfaceUI();
                return false;
            }

            string[] ids =
            {
                "mapa",
                "bolsa",
                "diario"
            }, nomes =
            {
                "Mapa  " + AtalhoUI("M"),
                "Bolsa  " + AtalhoUI("I"),
                "Caderno  " + AtalhoUI("J")
            };
            for (int i = 0; i < 3; i++)
                if (AbaTecido(new Rect(58 + i * 212, 134, 196, 40), nomes[i], painel == ids[i] || (i == 1 && painel == "receita"), true))
                {
                    painel = ids[i];
                    rolagemLista = rolagemDetalhe = Vector2.zero;
                    confirmarNovo = false;
                }

            Fundo(new Rect(29, 180, 1222, 2), AlfaTecido(ouro, .7f));
            return true;
        }

        private void PainelUI()
        {
            if (painel == "mapa")
            {
                MapaGuiadoUI();
                return;
            }

            if (painel == "arteLugar")
            {
                LugarIlustradoUI();
                return;
            }

            if (painel == "mapaCidade")
            {
                MapaCidadeUI();
                return;
            }

            if (painel == "prologo")
            {
                PrologoUI();
                return;
            }

            if (painel == "foto_viva")
            {
                FotoVivaUI();
                return;
            }

            if (painel == "entrevista_viva")
            {
                EntrevistaVivaUI();
                return;
            }

            if (painel == "primeiro_fio")
            {
                PrimeiroFioUI();
                return;
            }

            if (painel == "banda")
            {
                BandaUI();
                return;
            }

            if (painel == "atividade")
            {
                AtividadeRoteiroUI();
                return;
            }

            if (painel == "observacao")
            {
                ObservacaoRoteiroUI();
                return;
            }

            if (painel == "pausa")
            {
                PausaEditorialUI();
                return;
            }

            if (painel == "ajuda")
            {
                AjudaUI();
                return;
            }

            if (painel == "sobre")
            {
                SobreUI();
                return;
            }

            if (painel == "creditos")
            {
                CreditosUI();
                return;
            }

            if (painel == "visual")
            {
                OpcoesVisuaisTecido();
                return;
            }

            string titulo = painel == "mapa" ? "Mapa de Jaguaruana" : painel == "bolsa" ? "Bolsa de viagem" : painel == "receita" ? "Receita da rede" : "Caderno de memórias";
            if (!JanelaTecido(titulo, "ENTRE MEMÓRIAS E LENDAS"))
                return;
            if (painel == "mapa")
                return;
            if (painel == "bolsa")
                BolsaUI();
            else
                DiarioUI();
        }

        private void DialogoUI()
        {
            PrepararFalaLegivelUI();
            const float larguraTexto = 894f;
            float alturaTexto = AlturaTecido(textoExibidoDialogo, larguraTexto, tamanhoDialogoUI);
            float visivel = Mathf.Clamp(alturaTexto, 46f, 150f);
            float alturaPainel = Mathf.Max(184f, visivel + 116f);
            float y = 696f - alturaPainel;
            PainelTecido(new Rect(64, y, 1152, alturaPainel), algodaoUI);
            TramaHUD(new Rect(65, y + 12, 4, alturaPainel - 24));
            Rect moldura = new Rect(82, y + 20, 136, 144);
            ArredondadoHUD(moldura, papelUI);
            CosturaTecido(moldura, AlfaTecido(ouro, .40f));
            if (retratoExibidoDialogo != null)
                DesenharRetratoTecido(new Rect(91, y + 29, 118, 126), retratoExibidoDialogo, RecorteBustoDialogo());
            else IconeTecido("diario", new Rect(112, y + 48, 76, 76), acentoTextoUI);
            TextoTecido(new Rect(242, y + 18, 930, 32), nomeExibidoDialogo, 24, acentoTextoUI, true);
            rolagemDialogo = IniciarRolagemUI(new Rect(242, y + 58, 930, visivel),
                rolagemDialogo, new Rect(0, 0, larguraTexto, Mathf.Max(visivel, alturaTexto)));
            TextoTecido(new Rect(0, 0, larguraTexto, Mathf.Max(visivel, alturaTexto)),
                textoExibidoDialogo, tamanhoDialogoUI, textoPapelUI);
            TerminarRolagemUI();
            if (alturaTexto > visivel + 1f)
                TextoTecido(new Rect(982, y + 24, 190, 24), "Role para ler", 12, acentoTextoUI, false, TextAnchor.UpperRight);
            TextoTecido(new Rect(242, 655, 470, 24), TeclaAtual("E") + " · continuar   " + TeclaAtual("Esc") + " · sair", 13, textoPapelUI);
            if (pagina > 0 && BotaoTecido(new Rect(808, 644, 144, 36), "Anterior"))
            {
                pagina--;
                quadroDaAcao = Time.frameCount;
            }
            if (BotaoTecido(new Rect(968, 644, 218, 36), pagina + 1 == falas.Length ? "Concluir" : "Continuar →", true))
                Avancar();
        }

        private Texture2D ImagemTecido(string id)
        {
            var imagem = kitHD2D == null ? null : kitHD2D.Imagem(id);
            return imagem != null ? imagem : vidaV22 == null ? null : vidaV22.Imagem(id);
        }

        private void DiarioUI()
        {
            if (painel == "receita")
            {
                ReceitaTecido();
                return;
            }

            if (tramaTecida == null)
            {
                MensagemSemDadosTecido();
                return;
            }

            string[] ids =
            {
                "missoes",
                "rede",
                "memorias",
                "pessoas",
                "pistas",
                "achados",
                "fontes"
            }, nomes =
            {
                "Missões",
                "Rede",
                "Memórias",
                "Pessoas",
                "Pistas",
                "Achados",
                "Fontes"
            };
            for (int i = 0; i < ids.Length; i++)
                if (AbaTecido(new Rect(58 + i * 158, 204, 148, 34), nomes[i], abaCaderno == ids[i]))
                {
                    abaCaderno = ids[i];
                    rolagemLista = rolagemDetalhe = Vector2.zero;
                }

            if (abaCaderno == "missoes")
                MissoesTecido();
            else if (abaCaderno == "rede")
                RedeMemoriasUI();
            else if (abaCaderno == "pessoas")
                PessoasTecido();
            else if (abaCaderno == "pistas")
                PistasRoteiroUI();
            else if (abaCaderno == "achados")
                AchadosVivosUI();
            else if (abaCaderno == "fontes")
                FontesTecido();
            else
                RegistrosRoteiroUI();
        }

        private struct FonteEncontro
        {
            public string id, titulo, lugar, fonte, regiao;
        }

        private readonly List<FonteEncontro> fontesEncontros = new List<FonteEncontro>();
        private string fonteSelecionada;

        // Fonte de cada encontro já vivido (conversa, leitura ou observação), na ordem dos lugares.
        private List<FonteEncontro> FontesDosEncontros()
        {
            fontesEncontros.Clear();
            if (regioes == null)
                return fontesEncontros;
            var vistos = new HashSet<string>();
            foreach (var r in regioes)
            {
                if (r == null || r.dados == null || r.pontos == null)
                    continue;
                foreach (var p in r.pontos)
                    if (p != null && p.dados != null && !string.IsNullOrEmpty(p.dados.fonte) && EncontroVivido(p) && vistos.Add(p.dados.id))
                        fontesEncontros.Add(new FonteEncontro { id = p.dados.id, titulo = p.dados.nome, lugar = r.dados.nome, fonte = p.dados.fonte, regiao = r.dados.id });
            }

            return fontesEncontros;
        }

        // Vivido: o registro do próprio ponto já entrou na jornada, ou uma etapa de missão feita nele foi concluída.
        private bool EncontroVivido(MTMPonto p)
        {
            if (!string.IsNullOrEmpty(p.dados.evento) && estado.Tem(p.dados.evento))
                return true;
            if (tramaTecida == null || tramaTecida.missoes == null)
                return false;
            foreach (var m in tramaTecida.missoes)
                if (m.etapas != null)
                    foreach (var e in m.etapas)
                        if (e.ponto == p.dados.id && MTMTrama.Concluida(estado, e))
                            return true;
            return false;
        }

        private void FontesTecido()
        {
            var lista = FontesDosEncontros();
            if (lista.Count == 0)
            {
                TextoTecido(new Rect(260, 346, 760, 120), "Converse com as pessoas e examine os lugares: a fonte de cada encontro aparece aqui.", 23, textoPapelUI, false, TextAnchor.MiddleCenter);
                return;
            }

            if (!lista.Exists(f => f.id == fonteSelecionada))
                fonteSelecionada = lista[0].id;
            rolagemLista = IniciarRolagemUI(new Rect(58, 252, 350, 378), rolagemLista, new Rect(0, 0, 326, Mathf.Max(378, lista.Count * 66)));
            for (int i = 0; i < lista.Count; i++)
            {
                var f = lista[i];
                bool sel = f.id == fonteSelecionada;
                Rect r = new Rect(0, i * 66, 324, 56);
                Fundo(r, sel ? tinta : papelUI);
                TextoTecido(new Rect(14, r.y + 9, 296, 24), ResumoHUDClaroUI(f.titulo, 296, 24, 16, true), 16, sel ? textoSuperficieUI : textoPapelUI, true);
                TextoTecido(new Rect(14, r.y + 35, 296, 15), (f.lugar ?? "").ToUpperInvariant(), 10, sel ? acentoTextoUI : terracotaUI, true);
                if (AcaoTecido(r, "fonte:" + f.id))
                {
                    fonteSelecionada = f.id;
                    rolagemDetalhe = Vector2.zero;
                }
            }

            TerminarRolagemUI();
            var escolhida = lista.Find(f => f.id == fonteSelecionada);
            Fundo(new Rect(434, 252, 784, 378), papelUI);
            ImagemRegistroUI(new Rect(946, 274, 244, 152), escolhida.regiao, escolhida.id);
            TextoTecido(new Rect(460, 272, 460, 62), escolhida.titulo, 24, textoPapelUI, true);
            TextoTecido(new Rect(460, 342, 460, 18), (escolhida.lugar ?? "").ToUpperInvariant(), 12, terracotaUI, true);
            LosangoCompacta(new Rect(460, 412, 10, 10), ouro);
            TextoTecido(new Rect(478, 408, 440, 18), "FONTE", 12, terracotaUI, true);
            float altura = AlturaTecido(escolhida.fonte, 700, 19);
            rolagemDetalhe = IniciarRolagemUI(new Rect(460, 440, 730, 126), rolagemDetalhe, new Rect(0, 0, 704, Mathf.Max(126, altura)));
            TextoTecido(new Rect(0, 0, 700, altura), escolhida.fonte, 19, textoPapelUI);
            TerminarRolagemUI();
            TextoTecido(new Rect(460, 576, 730, 38), "Os diálogos e as atividades são adaptações ficcionais e didáticas. As referências completas estão em Sobre o jogo › Créditos e referências.", 12, AlfaTecido(textoPapelUI, .8f));
        }

        private void PessoasTecido()
        {
            var lista = tramaTecida.personagens;
            if (lista.Length == 0)
                return;
            if (!Array.Exists(lista, p => p.id == pessoaSelecionada))
                pessoaSelecionada = lista[0].id;
            rolagemLista = IniciarRolagemUI(new Rect(58, 252, 350, 378), rolagemLista, new Rect(0, 0, 326, Mathf.Max(378, lista.Length * 66)));
            for (int i = 0; i < lista.Length; i++)
            {
                var p = lista[i];
                bool sel = p.id == pessoaSelecionada;
                Rect r = new Rect(0, i * 66, 324, 56);
                Fundo(r, sel ? tinta : papelUI);
                var pontoLista = PontoTecido(p.regiao, p.id);
                if (pontoLista != null && pontoLista.retrato != null)
                    DesenharRetratoTecido(new Rect(8, r.y + 4, 46, 48), pontoLista.retrato, pontoLista.recorteRosto);
                TextoTecido(new Rect(66, r.y + 10, 248, 24), p.nome, 17, sel ? textoSuperficieUI : textoPapelUI, true);
                TextoTecido(new Rect(66, r.y + 35, 248, 15), estado.Tem(p.evento) ? "ENCONTRO REGISTRADO" : "A CONHECER", 10, sel ? acentoTextoUI : terracotaUI, true);
                if (AcaoTecido(r, "pessoa:" + p.id))
                {
                    pessoaSelecionada = p.id;
                    rolagemDetalhe = Vector2.zero;
                }
            }

            TerminarRolagemUI();
            var pessoa = Array.Find(lista, p => p.id == pessoaSelecionada);
            var ponto = PontoTecido(pessoa.regiao, pessoa.id);
            Fundo(new Rect(434, 252, 784, 378), papelUI);
            Fundo(new Rect(460, 274, 136, 158), tinta);
            if (ponto != null && ponto.retrato != null)
                DesenharRetratoTecido(new Rect(466, 280, 124, 146), ponto.retrato, ponto.recorteRosto);
            else
                IconeTecido("pessoa", new Rect(490, 310, 76, 76), acentoTextoUI);
            TextoTecido(new Rect(620, 276, 570, 40), pessoa.nome, 26, textoPapelUI, true);
            TextoTecido(new Rect(620, 325, 570, 32), pessoa.papel, 18, textoPapelUI);
            TextoTecido(new Rect(620, 366, 570, 48), pessoa.natureza + "\n" + NomeCurtoTecido(pessoa.regiao), 14, terracotaUI, true);
            TextoTecido(new Rect(460, 456, 730, 83), pessoa.descricao, 18, textoPapelUI);
            if (BotaoTecido(new Rect(460, 574, 730, 40), "Encontrar no mapa", true))
                AbrirMapaTecido(pessoa.regiao);
        }

        private void MensagemSemDadosTecido()
        {
            TextoTecido(new Rect(80, 290, 1120, 120), "A narrativa não foi encontrada. Confira se a pasta Resources veio junto com a atualização. O Console informa o arquivo esperado.", 22, textoPapelUI, false, TextAnchor.MiddleCenter);
        }

        private void OnDestroy()
        {
            if (losangoCompacta != null)
                Destroy(losangoCompacta);
            if (acabamentoOriginal != null)
            {
                acabamentoOriginal.Dispose();
                acabamentoOriginal = null;
            }

            if (kitHD2D != null)
            {
                kitHD2D.Dispose();
                kitHD2D = null;
            }

            arteTecida.Dispose();
            if (circuloTecido != null)
                Destroy(circuloTecido);
            foreach (var textura in linhasTecido.Values)
                if (textura != null)
                    Destroy(textura);
            linhasTecido.Clear();
            LimparRecursosRoteiro();
        }
    }
}
