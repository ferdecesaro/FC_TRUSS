using System;

namespace FC_Truss_Creator
{
    /// <summary>
    /// Especialista em Geometria Computacional para cálculos de diagonais de treliça.
    /// </summary>
    public static class DiagonalGeometry
    {
        public class DiagonalResult
        {
            public double Length { get; set; }
            public double Angle { get; set; } // Em graus (Global)
            public double CG_X_Void { get; set; } // CG X relativo ao início do VÃO LIVRE
            public double CG_Y_Void { get; set; } // CG Y relativo ao nó inferior do início do vão
            public bool Success { get; set; }
            public string Message { get; set; }
        }

        /// <summary>
        /// Calcula a diagonal exata que cabe dentro do VÃO LIVRE (Clear Space), suportando inclinação em ambos os banzos.
        /// </summary>
        public static DiagonalResult Calculate(
            double W_void,
            double H_start_void,
            double inc_top,
            double inc_bottom,
            double w_diagonal,
            double folga_g,
            bool ascending)
        {
            DiagonalResult result = new DiagonalResult();

            try
            {
                // Limites de folga lateral
                double x_min = folga_g;
                double x_max = W_void - folga_g;

                // Deduções verticais para folga perpendicular
                double cosTop = Math.Cos(Math.Atan(inc_top));
                double cosBottom = Math.Cos(Math.Atan(inc_bottom));
                double g_top = folga_g / cosTop;
                double g_bottom = folga_g / cosBottom;

                double bestL = 0;
                double bestTheta = 0;
                bool found = false;

                // Varredura de ângulos (Globalmente alinhados)
                double startDeg = ascending ? 1.0 : -89.0;
                double endDeg = ascending ? 89.0 : -1.0;
                double step = 1.0;

                for (int pass = 0; pass < 3; pass++)
                {
                    for (double deg = startDeg; deg <= endDeg; deg += step)
                    {
                        double theta = deg * Math.PI / 180.0;
                        double currentL = EstimateMaxLength(theta, W_void, H_start_void, inc_top, inc_bottom, w_diagonal, x_min, x_max, g_top, g_bottom);

                        if (currentL > bestL)
                        {
                            bestL = currentL;
                            bestTheta = deg;
                            found = true;
                        }
                    }

                    if (found)
                    {
                        startDeg = bestTheta - step;
                        endDeg = bestTheta + step;
                        step = step / 10.0;
                    }
                }

                if (!found || bestL < 10.0)
                {
                    result.Success = false;
                    result.Message = "Diagonal não cabe no vão.";
                    return result;
                }

                result.Success = true;
                result.Length = Math.Round(bestL, 6);
                result.Angle = Math.Round(bestTheta, 6);
                result.CG_X_Void = W_void / 2.0;

                // CG vertical no meio do vão livre exato no centro horizontal
                double y_bottom_at_cg = (result.CG_X_Void * inc_bottom) + g_bottom;
                double y_top_at_cg = H_start_void + (result.CG_X_Void * inc_top) - g_top;
                result.CG_Y_Void = (y_bottom_at_cg + y_top_at_cg) / 2.0;

                return result;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Message = "Erro: " + ex.Message;
                return result;
            }
        }

        private static double EstimateMaxLength(double theta, double W, double H_start, double inc_top, double inc_bottom, double w, double x_min, double x_max, double g_top, double g_bottom)
        {
            double midX = W / 2.0;
            double y_bot_mid = (midX * inc_bottom) + g_bottom;
            double y_top_mid = H_start + (midX * inc_top) - g_top;
            double midY = (y_bot_mid + y_top_mid) / 2.0;

            double cosT = Math.Cos(theta);
            double sinT = Math.Sin(theta);

            Func<double, double, bool> isInside = (lx, ly) =>
            {
                double gx = midX + (lx * cosT - ly * sinT);
                double gy = midY + (lx * sinT + ly * cosT);

                if (gx < x_min || gx > x_max) return false;

                double y_bot_limit = gx * inc_bottom + g_bottom;
                double y_top_limit = H_start + gx * inc_top - g_top;

                if (gy < y_bot_limit || gy > y_top_limit) return false;

                return true;
            };

            double minL = 0;
            double maxL = Math.Sqrt(W * W + (H_start + W * inc_top) * (H_start + W * inc_top)) * 1.5;

            for (int i = 0; i < 24; i++)
            {
                double testL = (minL + maxL) / 2.0;
                bool ok = isInside(testL / 2.0, w / 2.0) &&
                          isInside(testL / 2.0, -w / 2.0) &&
                          isInside(-testL / 2.0, w / 2.0) &&
                          isInside(-testL / 2.0, -w / 2.0);

                if (ok) minL = testL;
                else maxL = testL;
            }

            return minL;
        }
    }
}
