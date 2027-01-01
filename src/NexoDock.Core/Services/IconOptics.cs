namespace NexoDock.Core.Services;

/// <summary>Prepara os ícones para ficarem nítidos e com o mesmo tamanho aparente. Trabalha em BGRA de 32 bits.</summary>
public static class IconOptics
{
    private const int VisibleAlpha = 16;

    /// <summary>Resolução guardada: a maior que o ícone pode ocupar na tela, sem gastar memória à toa.</summary>
    public static int SourceSize(double pixels) => pixels <= 128 ? 128 : 256;

    /// <summary>
    /// Converte para alfa pré-multiplicado, se ainda não for. Sem isso, as bordas suavizadas viram pontos claros.
    /// A tolerância evita converter duas vezes imagens que só têm erro de arredondamento.
    /// </summary>
    public static void Premultiply(byte[] b)
    {
        bool straight = false;
        for (int i = 0; i < b.Length && !straight; i += 4) { int a = b[i + 3] + 4; straight = b[i] > a || b[i + 1] > a || b[i + 2] > a; }
        if (!straight) return;
        for (int i = 0; i < b.Length; i += 4) { int a = b[i + 3]; for (int c = 0; c < 3; c++) b[i + c] = (byte)((b[i + c] * a + 127) / 255); }
    }

    /// <summary>Reduz pela metade com a média exata de cada bloco de 2×2, enquanto sobrar resolução.</summary>
    public static (int W, int H, byte[] Px) Reduce(int w, int h, byte[] px, int size)
    {
        while (Math.Max(w, h) >= size * 2 && w % 2 == 0 && h % 2 == 0)
        {
            int nw = w / 2, nh = h / 2; var o = new byte[nw * nh * 4];
            for (int y = 0; y < nh; y++) for (int x = 0; x < nw; x++) for (int c = 0; c < 4; c++)
            {
                int p = (y * 2 * w + x * 2) * 4 + c;
                o[(y * nw + x) * 4 + c] = (byte)((px[p] + px[p + 4] + px[p + w * 4] + px[p + w * 4 + 4] + 2) / 4);
            }
            (w, h, px) = (nw, nh, o);
        }
        return (w, h, px);
    }

    /// <summary>
    /// Remove margens vazias e centraliza em um quadro quadrado. Quadrados cheios ficam um pouco menores que
    /// círculos e formas irregulares, para todos parecerem do mesmo tamanho. Não redimensiona: só muda o quadro.
    /// </summary>
    public static (int Size, byte[] Px) Balance(int w, int h, byte[] px)
    {
        int x0 = w, y0 = h, x1 = -1, y1 = -1; double area = 0;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            int a = px[(y * w + x) * 4 + 3]; area += a / 255.0;
            if (a < VisibleAlpha) continue;
            if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y;
        }
        if (x1 < 0) { x0 = y0 = 0; x1 = w - 1; y1 = h - 1; }
        int cw = x1 - x0 + 1, ch = y1 - y0 + 1, max = Math.Max(cw, ch);
        double fill = Math.Clamp(Math.Sqrt(.8 * max * max / Math.Max(1, area)), .9, 1);
        int size = (int)Math.Ceiling(max / fill), ox = (size - cw) / 2, oy = (size - ch) / 2; var o = new byte[size * size * 4];
        for (int y = 0; y < ch; y++) Buffer.BlockCopy(px, ((y0 + y) * w + x0) * 4, o, ((oy + y) * size + ox) * 4, cw * 4);
        return (size, o);
    }
}
