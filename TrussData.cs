using System;
using System.Collections.Generic;

namespace FC_Truss_Creator
{
    public enum TrussAlignment { Middle_A5, Front_A3, Back_A9 }
    public enum VerticalAlignment { Bottom, Middle, Top }
    public enum GeometryModel { Model_1, Model_2, Model_3, Model_4, Model_5, Model_6, Model_7, Model_8 }

    /// <summary>
    /// Conjunto completo de propriedades para um componente ou set.
    /// </summary>
    [Serializable]
    public class TrussProfileSet
    {
        public string Profile { get; set; } = "";
        public string Material { get; set; } = "A36";
        public string Prefix { get; set; } = "";
        public int StartNo { get; set; } = 1;
        public string Name { get; set; } = "";
        public string Class { get; set; } = "1";
    }

    /// <summary>
    /// Definição de mapeamento de índices e configurações extras (Twin, Clearance).
    /// </summary>
    [Serializable]
    public class TrussMemberGroup
    {
        public string ProfileIndices { get; set; } = "1";
        public int IsTwin { get; set; } = 0; // 0=No, 1=Yes
        public string TwinType { get; set; } = "L";
        public double Clearance { get; set; } = 0.0;
    }

    /// <summary>
    /// Classe de dados para armazenar parâmetros da treliça.
    /// </summary>
    [Serializable]
    public class TrussData
    {
        public List<TrussProfileSet> ProfileSets { get; set; } = new List<TrussProfileSet>();

        // Members Directly Defined
        public List<TrussProfileSet> Chords { get; set; } = new List<TrussProfileSet>();

        // Member Groups (Indexed)
        public List<TrussMemberGroup> WebGroups { get; set; } = new List<TrussMemberGroup>();

        public TrussData()
        {
            // Inicializa com 7 sets
            for (int i = 0; i < 7; i++)
            {
                var s = new TrussProfileSet();
                s.Class = "1";
                if (i == 0)
                {
                    s.Profile = "U127X50X3";
                    s.Material = "A36";
                    s.Name = PluginLocalizer.GetString("Name_Diagonal", "DIAGONAL");
                    s.Prefix = "D";
                }
                else if (i == 1)
                {
                    s.Profile = "U120X40X2.25";
                    s.Material = "A36";
                    s.Name = PluginLocalizer.GetString("Name_Vertical", "VERTICAL");
                    s.Prefix = PluginLocalizer.GetString("Prefix_Vertical", "V");
                }
                else
                {
                    s.Material = "A36";
                }
                ProfileSets.Add(s);
            }

            // Defaults Chords (0=Top, 1=Bottom)
            for (int i = 0; i < 2; i++)
            {
                var s = new TrussProfileSet();
                s.Profile = "U127X50X3";
                s.Material = "A36";
                s.Prefix = "CH";
                s.Name = i == 0 ? PluginLocalizer.GetString("Name_ChordTop", "TOP CHORD") : PluginLocalizer.GetString("Name_ChordBottom", "BOTTOM CHORD");
                s.Class = "2";
                Chords.Add(s);
            }

            // Default Web Groups (0=Diagonals, 1=Verticals 1, 2=Verticals 2)
            for (int i = 0; i < 3; i++)
            {
                var g = new TrussMemberGroup();
                g.ProfileIndices = "2"; // Use Set 2 by default for all web members
                WebGroups.Add(g);
            }
        }

        // ===== GEOMETRIA DA TRELIÇA =====
        public double Height { get; set; } = 2000.0;
        public double Height2 { get; set; } = 2000.0;
        public double SlopeAngle { get; set; } = 0.0;
        public bool UseAngleForSlope { get; set; } = true;
        public int PanelCount { get; set; } = 6;
        public TrussAlignment Alignment { get; set; } = TrussAlignment.Middle_A5;
        public VerticalAlignment VerticalAlignment { get; set; } = VerticalAlignment.Bottom;
        public GeometryModel Model { get; set; } = GeometryModel.Model_1;

        // ===== AJUSTES DE GEOMETRIA =====
        public double StartOffset { get; set; } = 0.0;
        public double EndOffset { get; set; } = 0.0;
        public double VerticalEndOffset { get; set; } = 10.0;
        public double DiagonalEndOffset { get; set; } = 10.0;
        public string DiagonalPattern { get; set; } = "";
        public string VerticalPattern { get; set; } = "";
        public string DoubleVerticalPattern { get; set; } = "";
        public string CustomSpacing { get; set; } = "";

        // ===== IDENTIFICAÇÃO =====
        public string TrussID { get; set; } = string.Empty;
    }
}
