using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Forms;

namespace FC_Truss_Creator
{
    public static class PluginLocalizer
    {
        private static bool _isPtBr;
        private static Dictionary<string, string> _translations;

        static PluginLocalizer()
        {
            Initialize();
        }

        private static void Initialize()
        {
            _isPtBr = false; // Default to English

            try
            {
                // 1. Tenta detectar via Tekla Advanced Option XS_LANGUAGE
                string xsLang = string.Empty;
                Tekla.Structures.TeklaStructuresSettings.GetAdvancedOption("XS_LANGUAGE", ref xsLang);

                if (!string.IsNullOrEmpty(xsLang))
                {
                    string upperLang = xsLang.ToUpper();
                    // PTB = Portuguese (Brazil), PTG = Portuguese (Portugal)
                    if (upperLang.Contains("PTB") || upperLang.Contains("PTG") || upperLang.Contains("PORTUGUESE"))
                    {
                        _isPtBr = true;
                    }
                }
                // Se XS_LANGUAGE for vazio, mantemos _isPtBr = false (Inglês)
                // Não faremos mais fallback para Cultura do Sistema para evitar falsos positivos
                // em máquinas configuradas em PT-BR mas rodando Tekla em Inglês.
            }
            catch
            {
                // Fallback seguro: Inglês
                _isPtBr = false;
            }

            // DEBUG: Remover após corrigir
            // MessageBox.Show($"Debug Language Detection:\n{debugInfo}\nIsPtBr: {_isPtBr}", "PluginLocalizer Debug");

            // Dicionario de Traducoes PT-BR (ASCII Normalized)
            _translations = new Dictionary<string, string>
            {
                // General
                { "Yes", "Sim" },
                { "No", "Nao" },
                
                // CatalogForm
                { "Title_Material", "Selecionar Material" },
                { "Title_Profile", "Selecionar Perfil" },
                { "Label_Search", "Filtrar:" },
                { "Btn_Select", "Selecionar" },
                { "Btn_Cancel", "Cancelar" },
                { "Group_Others", "Outros" },
                
                // Profile Groups
                { "Group_ProfileI", "Perfil I" },
                { "Group_ProfileL", "Perfil L" },
                { "Group_ProfileU", "Perfil U" },
                { "Group_ProfileC", "Perfil C" },
                { "Group_ProfileT", "Perfil T" },
                { "Group_Circular", "Secao Circular" },
                { "Group_Hollow", "Secao Tubular" },
                { "Group_Bar", "Barra Chata" },
                { "Group_Steel", "Aco" }, 
                
                // MainForm - Titles & Toolbar
                // REVERTED: Title should not be translated
                { "Main_Title", "FC_Truss" },
                { "Type_Straight", "Plana" },
                { "Type_Shear", "Tesoura" },
                { "Btn_Save", "Salvar" },
                { "Btn_Load", "Carregar" },
                { "Btn_SaveAs", "Salvar como" },
                { "Btn_Help", "Ajuda..." },
                { "Btn_ChooseTemplate", "Escolher Modelo" },
                { "Default_Filename", "padrao" },
                { "Tab_Dimensions", "Dimensoes" },
                { "Tab_Parts", "Pecas" },
                { "Tab_Connections", "Ligacoes" },
                
                // MainForm - Geometry
                { "Label_Height", "Altura 1 (mm):" },
                { "Label_Height2", "Altura 2 (mm):" },
                { "Label_Slope", "Angulo Inclin.:" },
                { "Check_UseAngle", "Usar Angulo" },
                { "Label_Panels", "Paineis:" },
                { "Label_Spacing", "Espacamento (mm):" },
                { "Label_Align_Horiz", "Alinhamento Horiz:" },
                { "Label_Align_Vert", "Alinhamento Vert:" },
                { "Label_StartOffset", "Offset Inicio (mm):" },
                { "Label_EndOffset", "Offset Fim (mm):" },
                { "Label_VertOffset", "Afasta. Montante (mm):" },
                { "Label_DiagOffset", "Afasta. Diagonal (mm):" },
                { "Label_DiagPattern", "Padrao Diagonais:" },
                
                // MainForm - Headers
                { "Header_Profile", "Perfil" },
                { "Header_Prefix", "Pref." },
                { "Header_StartNo", "Inic." },
                { "Header_Material", "Material" },
                { "Header_Name", "Nome" },
                { "Header_Class", "Classe" },
                { "Header_Comment", "Comentario" },
                { "Header_Clearance", "Folga" },
                
                // MainForm - Rows
                { "Row_Chords", "Banzos" },
                { "Row_VertStart", "Montante Ext." },
                { "Row_VertMid", "Montante Cent." },
                { "Row_Diagonals", "Diagonais" },
                
                // MainForm - Action Buttons
                { "Btn_Create", "Criar" },
                { "Btn_Modify", "Modificar" },
                { "Btn_Reposition", "Reposicionar" },
                { "Btn_Get", "Obter" },
                
                // Messages / Tooltips
                { "Tip_Spacing", "Opcional. Ex: 1500 2*2000 1500 (deixe vazio para espacamento uniforme)" },
                { "Msg_Select_Start", "Selecione o ponto inicial da trelica (ESC para sair)" },
                { "Msg_Select_End", "Selecione o ponto final da trelica" },
                { "Msg_Select_Truss_Repo", "Selecione a trelica para reposicionar (clique em qualquer montante)" },
                { "Msg_Select_New_Start", "Selecione o NOVO ponto inicial da trelica" },
                { "Msg_Select_New_End", "Selecione o NOVO ponto final da trelica" },
                { "Msg_Preset_Loaded", "Preset carregado com sucesso!" },
                { "Msg_Data_Loaded", "Dados carregados com sucesso!" },
                { "Msg_Error_Selection", "Erro durante a selecao de pontos" },
                { "Msg_Unexpected_Error", "Erro inesperado ao criar trelica" },
                { "Msg_Connection_Error", "Erro de Conexao" },
                { "Msg_Modifying", "Editando" },
                { "Msg_Finished", "Concluido!" },
                
                // Member Names
                { "Name_Chord", "BANZO" },
                { "Name_Vertical", "MONTANTE" },
                { "Name_EndVertical", "MONTANTE EXT." },
                { "Name_Diagonal", "DIAGONAL" },
                { "Prefix_Vertical", "M" },
                { "Row_TopChord", "Banzo Superior" },
                { "Row_BottomChord", "Banzo Inferior" },
                { "Header_Mat", "Material" },
                { "Header_Cls", "Classe" },
                { "Label_Verticals1", "Montantes 1" },
                { "Label_Verticals2", "Montantes 2" }
            };
        }

        public static string GetString(string key, string defaultValue)
        {
            if (_isPtBr && _translations.ContainsKey(key))
            {
                return _translations[key];
            }
            return defaultValue;
        }

        public static string GetString(string key)
        {
            return GetString(key, key);
        }

        public static bool IsPortuguese => _isPtBr;
    }
}
