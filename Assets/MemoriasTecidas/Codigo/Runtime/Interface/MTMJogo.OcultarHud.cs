using UnityEngine;

namespace MemoriasTecidas.MundoV2
{
    // Ocultar a interface também pelo botão, junto dos atalhos (bolsa, mapa e caderno), além do F1.
    // Oculta, fica só um botão discreto no mesmo canto para trazer a interface de volta.
    public sealed partial class MTMJogo
    {
        private Texture2D texOlhoHUD;
        // As fotos ":semhud" do teste saem sem nada da interface, nem o botão de mostrar.
        private bool fotoSemInterface;

        private void AlternarInterface()
        {
            interfaceVisivel = !interfaceVisivel;
            if (vidaV22 != null)
                vidaV22.mostrarInterface = interfaceVisivel;
            quadroDaAcao = Time.frameCount;
        }

        // Um olho desenhado (amêndoa com a pupila); riscado quando a interface está oculta.
        private Texture2D OlhoHUD()
        {
            if (texOlhoHUD != null)
                return texOlhoHUD;
            const int n = 64;
            texOlhoHUD = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Olho_HUD", hideFlags = HideFlags.DontSave, filterMode = FilterMode.Bilinear };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x - 31.5f) / 30f, v = (y - 31.5f) / 30f;
                    // Borda da amêndoa: dois arcos que se encontram nas pontas.
                    float meia = .62f * (1f - u * u);
                    float borda = Mathf.Abs(Mathf.Abs(v) - meia) * 30f;
                    float a = Mathf.Abs(u) <= 1f ? Mathf.Clamp01(2.6f - borda) : 0f;
                    float r = Mathf.Sqrt(u * u + v * v) * 30f;
                    a = Mathf.Max(a, Mathf.Clamp01(10.5f - r));
                    px[y * n + x] = new Color(1f, 1f, 1f, a);
                }
            texOlhoHUD.SetPixels(px);
            texOlhoHUD.Apply(false, true);
            return texOlhoHUD;
        }

        private void IconeOlhoHUD(Rect r, Color cor, bool riscado)
        {
            Color antiga = GUI.color;
            GUI.color = cor;
            GUI.DrawTexture(r, OlhoHUD(), ScaleMode.ScaleToFit, true);
            GUI.color = antiga;
            if (riscado)
            {
                var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(-35f, r.center);
                Fundo(new Rect(r.x - 2, r.center.y - 1.5f, r.width + 4, 3), cor);
                GUI.matrix = m;
            }
        }

        private void BotaoOcultarHUD(Rect r, float alfa)
        {
            PainelHUD(r, alfa);
            IconeOlhoHUD(new Rect(r.x + 15, r.y + 13, 28, 28), AlfaTecido(CremeHUD, alfa), true);
            TeclaHUD(r.xMax - 18, r.yMax - 16, "F1", alfa, 10, 24f);
            if (AcaoTecido(r, "hud:ocultar"))
                AlternarInterface();
        }

        // Com a interface oculta: só o botão de mostrar, no lugar do botão de ocultar, bem discreto.
        private void BotaoMostrarHUD()
        {
            if (fotoSemInterface)
                return;
            Rect r = new Rect(1260 - 4 * 68f + 10f, 642, 58, 58);
            bool sobre = r.Contains(Event.current.mousePosition);
            float a = sobre ? 1f : .45f;
            PainelHUD(r, a);
            IconeOlhoHUD(new Rect(r.x + 15, r.y + 13, 28, 28), AlfaTecido(CremeHUD, a), false);
            TeclaHUD(r.xMax - 18, r.yMax - 16, "F1", a, 10, 24f);
            if (AcaoTecido(r, "hud:mostrar"))
                AlternarInterface();
        }
    }
}
