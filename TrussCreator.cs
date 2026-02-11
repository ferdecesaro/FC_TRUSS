using System;
using System.Linq;
using System.Collections.Generic;
using TSM = Tekla.Structures.Model;
using TSG = Tekla.Structures.Geometry3d;
using Tekla.Structures.Catalogs;
using System.Windows.Forms;

namespace FC_Truss_Creator
{
    /// <summary>
    /// Classe responsÃ¡vel pela criaÃ§Ã£o de treliÃ§as metÃ¡licas paramÃ©tricas no Tekla Structures
    /// </summary>
    public class TrussCreator
    {
        private readonly TSM.Model _model;
        private readonly TrussData _data;
        private readonly List<TSM.ModelObject> _createdObjects;
        private readonly Dictionary<string, List<TSM.Beam>> _reusableParts;

        // Pontos de referÃªncia originais (entrada do usuÃ¡rio) - usados para armazenar geometria sem offset
        private TSG.Point _referenceStartPoint;
        private TSG.Point _referenceEndPoint;
        private TSG.Vector _trussDirection; // DireÃ§Ã£o longitudinal da treliÃ§a (Global)
        private List<TSG.Point> _topNodes;
        private List<TSG.Point> _bottomNodes;

        // Constantes para identificaÃ§Ã£o de treliÃ§as no Tekla (UDAs)
        public const string UDA_TRUSS_ID = "FC_TRUSS_ID";
        public const string UDA_TRUSS_ROLE = "FC_TRUSS_ROLE";
        public const string UDA_TRUSS_GEOM = "FC_TRUSS_GEOM"; // "Start" ou "End" para banzos

        // UDAs de ParÃ¢metros (Para Smart Selection)
        public const string UDA_PARAM_HEIGHT = "FC_TRUSS_HEIGHT";
        public const string UDA_PARAM_HEIGHT2 = "FC_TR_HEIGHT2";
        public const string UDA_PARAM_SLOPE_ANGLE = "FC_TR_ANGLE";
        public const string UDA_PARAM_USE_ANGLE = "FC_TR_USE_ANGLE";
        public const string UDA_PARAM_PANELS = "FC_TRUSS_PANELS";
        public const string UDA_PARAM_ALIGNMENT = "FC_TRUSS_ALIGN";
        public const string UDA_PARAM_VERT_ALIGN = "FC_TRUSS_VERT_ALIGN";
        public const string UDA_PARAM_MODEL = "FC_TRUSS_MODEL";
        public const string UDA_PARAM_START_OFFSET = "FC_TRUSS_START_OFFSET";
        public const string UDA_PARAM_END_OFFSET = "FC_TRUSS_END_OFFSET";
        public const string UDA_PARAM_VERT_END_OFFSET = "FC_TRUSS_VERT_END_OFFSET";
        public const string UDA_PARAM_DIAG_END_OFFSET = "FC_TRUSS_DIAG_END_OFFSET";
        public const string UDA_PARAM_CUSTOM_SPACING = "FC_TRUSS_SPACING";
        public const string UDA_PARAM_DIAG_PATTERN = "FC_TRUSS_DIAG_PAT";
        public const string UDA_PARAM_VERT_PATTERN = "FC_TRUSS_VERT_PAT";
        public const string UDA_PARAM_DOUBLE_VERTS = "FC_TRUSS_DBL_VERTS";


        private const string UDA_PARAM_PROF_CHORD = "FC_TR_PROF_CHORD";
        private const string UDA_PARAM_PROF_VERT = "FC_TR_PROF_VERT";
        private const string UDA_PARAM_PROF_DIAG = "FC_TR_PROF_DIAG";

        private const string UDA_PARAM_MAT_CHORD = "FC_TR_MAT_CHORD";
        private const string UDA_PARAM_MAT_VERT = "FC_TR_MAT_VERT";
        private const string UDA_PARAM_MAT_DIAG = "FC_TR_MAT_DIAG";

        private const string UDA_PARAM_PRE_CHORD = "FC_TR_PRE_CHORD";
        private const string UDA_PARAM_PRE_VERT = "FC_TR_PRE_VERT";
        private const string UDA_PARAM_PRE_DIAG = "FC_TR_PRE_DIAG";

        private const string UDA_PARAM_ST_CHORD = "FC_TR_ST_CHORD";
        private const string UDA_PARAM_ST_VERT = "FC_TR_ST_VERT";
        private const string UDA_PARAM_ST_DIAG = "FC_TR_ST_DIAG";

        private const string UDA_PARAM_NAME_CHORD = "FC_TR_NAME_CHORD";
        private const string UDA_PARAM_NAME_VERT = "FC_TR_NAME_VERT";
        private const string UDA_PARAM_NAME_END_VERT = "FC_TR_NAME_ST_V";
        private const string UDA_PARAM_NAME_DIAG = "FC_TR_NAME_DIAG";

        private const string UDA_PARAM_CLS_CHORD = "FC_TR_CLS_CHORD";
        private const string UDA_PARAM_CLS_VERT = "FC_TR_CLS_VERT";
        private const string UDA_PARAM_CLS_END_VERT = "FC_TR_CLS_ST_V";
        private const string UDA_PARAM_CLS_DIAG = "FC_TR_CLS_DIAG";

        private const string UDA_PARAM_COM_CHORD = "FC_TR_COM_CHORD";
        private const string UDA_PARAM_COM_VERT = "FC_TR_COM_VERT";
        private const string UDA_PARAM_COM_END_VERT = "FC_TR_COM_ST_V";
        private const string UDA_PARAM_COM_DIAG = "FC_TR_COM_DIAG";

        private const string UDA_PARAM_PROF_START_VERT = "FC_TR_PROF_ST_V";
        private const string UDA_PARAM_MAT_START_VERT = "FC_TR_MAT_ST_V";
        private const string UDA_PARAM_PRE_START_VERT = "FC_TR_PRE_ST_V";
        private const string UDA_PARAM_ST_START_VERT = "FC_TR_ST_ST_V";
        private const string UDA_PARAM_NAME_START_VERT = "FC_TR_NAME_ST_V";

        public TrussCreator(TrussData data)
        {
            _model = new TSM.Model();
            _data = data ?? new TrussData();
            _createdObjects = new List<TSM.ModelObject>();
            _reusableParts = new Dictionary<string, List<TSM.Beam>>();
        }

        /// <summary>
        /// Cria uma treliÃ§a paramÃ©trica entre dois pontos
        /// </summary>
        /// <param name="startPoint">Ponto inicial da treliÃ§a</param>
        /// <param name="endPoint">Ponto final da treliÃ§a</param>
        /// <returns>Lista de objetos criados</returns>
        public List<TSM.ModelObject> CreateTruss(TSG.Point startPoint, TSG.Point endPoint)
        {
            try
            {
                if (!_model.GetConnectionStatus())
                {
                    throw new Exception("Tekla Structures nÃ£o estÃ¡ conectado.");
                }

                _createdObjects.Clear();

                // Gera um novo ID se nÃ£o houver um (nova criaÃ§Ã£o)
                if (string.IsNullOrEmpty(_data.TrussID))
                {
                    _data.TrussID = Guid.NewGuid().ToString();
                }

                // Ensure ProfileSets are initialized
                if (_data.ProfileSets == null || _data.ProfileSets.Count == 0)
                {
                    _data.ProfileSets = new List<TrussProfileSet>();
                    for (int i = 0; i < 10; i++) _data.ProfileSets.Add(new TrussProfileSet());
                }
                // Ensure internal objects are not null
                for (int k = 0; k < _data.ProfileSets.Count; k++) if (_data.ProfileSets[k] == null) _data.ProfileSets[k] = new TrussProfileSet();

                // Ensure WebGroups are initialized
                if (_data.WebGroups == null) _data.WebGroups = new List<TrussMemberGroup>();
                while (_data.WebGroups.Count < 4) _data.WebGroups.Add(new TrussMemberGroup());
                // Non-null elements
                for (int k = 0; k < _data.WebGroups.Count; k++) if (_data.WebGroups[k] == null) _data.WebGroups[k] = new TrussMemberGroup();

                // ===== CÃLCULO DA GEOMETRIA BASE =====
                // Mede a distÃ¢ncia horizontal entre o ponto inicial e final da treliÃ§a
                double totalLength = TSG.Distance.PointToPoint(startPoint, endPoint);

                // Cria um vetor que aponta do inÃ­cio ao fim da treliÃ§a
                // Este vetor serÃ¡ usado para posicionar os painÃ©is ao longo do comprimento
                _trussDirection = new TSG.Vector(endPoint - startPoint);
                _trussDirection.Normalize(); // Transforma em vetor unitÃ¡rio (comprimento = 1)

                // Vetor que aponta para cima (eixo Z positivo)
                TSG.Vector verticalUp = new TSG.Vector(0, 0, 1);

                // Armazena os pontos de referÃªncia originais (sem offset) para persistir nos UDAs
                // Isso garante que modificaÃ§Ãµes futuras usem sempre os pontos de referÃªncia corretos
                _referenceStartPoint = new TSG.Point(startPoint.X, startPoint.Y, startPoint.Z);
                _referenceEndPoint = new TSG.Point(endPoint.X, endPoint.Y, endPoint.Z);

                _topNodes = new List<TSG.Point>();
                _bottomNodes = new List<TSG.Point>();

                // ===== APLICAÃ‡ÃƒO DE OFFSETS =====
                // Aplica offsets de inÃ­cio e fim ao longo da direÃ§Ã£o da treliÃ§a
                // Offset positivo: avanÃ§a na direÃ§Ã£o; Offset negativo: recua
                TSG.Point adjustedStart = new TSG.Point(
                    startPoint.X + _trussDirection.X * _data.StartOffset,
                    startPoint.Y + _trussDirection.Y * _data.StartOffset,
                    startPoint.Z + _trussDirection.Z * _data.StartOffset
                );

                TSG.Point adjustedEnd = new TSG.Point(
                    endPoint.X - _trussDirection.X * _data.EndOffset,  // Negativo para "puxar" de volta
                    endPoint.Y - _trussDirection.Y * _data.EndOffset,
                    endPoint.Z - _trussDirection.Z * _data.EndOffset
                );

                // Usa os pontos ajustados para criar a treliÃ§a
                startPoint = adjustedStart;
                endPoint = adjustedEnd;

                // RECALCULO DO COMPRIMENTO PARA ESPAÃ‡AMENTO CUSTOMIZADO
                // Se o usuÃ¡rio definiu espaÃ§amentos, o comprimento da treliÃ§a deve obedecer a soma desses espaÃ§amentos
                totalLength = TSG.Distance.PointToPoint(startPoint, endPoint);
                List<double> customSpacings = ParseCustomSpacing(_data.CustomSpacing, _data.PanelCount);
                bool useCustomSpacing = customSpacings.Count > 0;

                if (useCustomSpacing)
                {
                    double customLength = customSpacings.Sum();
                    // Atualiza o comprimento total
                    totalLength = customLength;
                    // Atualiza o ponto final considerando a direÃ§Ã£o e novo comprimento
                    endPoint = new TSG.Point(
                        startPoint.X + _trussDirection.X * totalLength,
                        startPoint.Y + _trussDirection.Y * totalLength,
                        startPoint.Z + _trussDirection.Z * totalLength
                    );
                }

                // Calcula o deslocamento vertical baseado no alinhamento
                double zOffset = 0;
                if (_data.VerticalAlignment == VerticalAlignment.Middle) zOffset = -_data.Height / 2.0;
                else if (_data.VerticalAlignment == VerticalAlignment.Top) zOffset = -_data.Height;

                // Banzo inferior: viga horizontal na parte de baixo da treliÃ§a
                TSG.Point bottomChordStart = new TSG.Point(startPoint.X, startPoint.Y, startPoint.Z + zOffset);
                TSG.Point bottomChordEnd = new TSG.Point(endPoint.X, endPoint.Y, endPoint.Z + zOffset);

                // Banzo superior: viga horizontal na parte de cima da treliÃ§a
                // Agora suporta altura variÃ¡vel (tesoura)
                double heightEnd = _data.Height2;
                if (_data.UseAngleForSlope)
                {
                    // Calcula altura final com base no Ã¢ngulo: tan(theta) = deltaH / L
                    // h2 = h1 + L * tan(theta_rad)
                    double angleRad = _data.SlopeAngle * Math.PI / 180.0;
                    heightEnd = _data.Height + totalLength * Math.Tan(angleRad);
                }

                TSG.Point topChordStart = new TSG.Point(bottomChordStart.X, bottomChordStart.Y, bottomChordStart.Z + _data.Height);
                TSG.Point topChordEnd = new TSG.Point(bottomChordEnd.X, bottomChordEnd.Y, bottomChordEnd.Z + heightEnd);

                // ===== CRIAÃ‡ÃƒO DOS BANZOS =====
                // Os banzos sÃ£o as vigas principais horizontais (superior e inferior)
                // Eles correm ao longo de todo o comprimento da treliÃ§a

                // Cria banzo inferior (viga horizontal de baixo)
                try
                {
                    TSM.Beam bottomChord = CreateChordBeam(bottomChordStart, bottomChordEnd, isTopChord: false, role: "BottomChord");
                    if (bottomChord != null) _createdObjects.Add(bottomChord);

                    // Cria banzo superior (viga horizontal de cima)
                    TSM.Beam topChord = CreateChordBeam(topChordStart, topChordEnd, isTopChord: true, role: "TopChord");
                    if (topChord != null) _createdObjects.Add(topChord);
                }
                catch (Exception ex) { throw new Exception($"Erro ao criar Banzos: {ex.Message}", ex); }

                // ===== CRIAÃ‡ÃƒO DOS NÃ“S DA TRELIÃ‡A =====
                // NÃ³s sÃ£o os pontos de encontro entre as vigas
                // Um painel Ã© o espaÃ§o entre dois montantes consecutivos

                // IMPORTANTE: Recalcula o comprimento total APÃ“S aplicar os offsets
                // Isso garante que montantes e diagonais sejam posicionados corretamente
                totalLength = TSG.Distance.PointToPoint(bottomChordStart, bottomChordEnd);

                // ===== ESPAÃ‡AMENTO CUSTOMIZADO OU UNIFORME =====
                // customSpacings e useCustomSpacing jÃ¡ foram calculados anteriormente

                // Calcula distÃ¢ncias acumuladas para cada nÃ³
                List<double> cumulativeDistances = new List<double>();
                cumulativeDistances.Add(0.0); // Primeiro nÃ³ sempre em 0

                if (useCustomSpacing)
                {
                    // EspaÃ§amento customizado - acumula distÃ¢ncias
                    double accumulated = 0.0;
                    for (int i = 0; i < customSpacings.Count; i++)
                    {
                        accumulated += customSpacings[i];
                        cumulativeDistances.Add(accumulated);
                    }
                }
                else
                {
                    // EspaÃ§amento uniforme (modo original)
                    double panelLength = totalLength / _data.PanelCount;
                    for (int panelIndex = 1; panelIndex <= _data.PanelCount; panelIndex++)
                    {
                        cumulativeDistances.Add(panelIndex * panelLength);
                    }
                }

                // Listas para armazenar os pontos onde as vigas se encontram
                List<TSG.Point> bottomNodes = new List<TSG.Point>(); // NÃ³s do banzo inferior
                List<TSG.Point> topNodes = new List<TSG.Point>();    // NÃ³s do banzo superior

                // Percorre e cria cada ponto de encontro ao longo da treliÃ§a
                for (int panelIndex = 0; panelIndex <= _data.PanelCount; panelIndex++)
                {
                    double distanceFromStart = cumulativeDistances[panelIndex];

                    // Comportamento alterado: NÃƒO normaliza mais.
                    // O comprimento total jÃ¡ foi ajustado para refletir a soma dos espaÃ§amentos.
                    double normalizedDistance = distanceFromStart;

                    // Cria o ponto no banzo inferior (embaixo)
                    TSG.Point bottomNode = new TSG.Point(
                        bottomChordStart.X + _trussDirection.X * normalizedDistance,
                        bottomChordStart.Y + _trussDirection.Y * normalizedDistance,
                        bottomChordStart.Z + _trussDirection.Z * normalizedDistance
                    );
                    _bottomNodes.Add(bottomNode);
                    bottomNodes.Add(bottomNode);

                    // Cria o ponto correspondente no banzo superior (em cima)
                    // Altura interpolada linearmente entre h1 e h2
                    double currentHeight = _data.Height + (heightEnd - _data.Height) * (normalizedDistance / totalLength);

                    TSG.Point topNode = new TSG.Point(
                        bottomNode.X,
                        bottomNode.Y,
                        bottomNode.Z + currentHeight
                    );
                    _topNodes.Add(topNode);
                }

                // Copy to original lists (backwards compatibility if needed, but we use fields now)
                topNodes = _topNodes;
                bottomNodes = _bottomNodes;


                // ===== CRIAÃ‡ÃƒO DOS MONTANTES E DIAGONAIS =====
                // Montantes: vigas verticais que conectam o banzo de cima com o de baixo
                // Diagonais: vigas inclinadas que formam o padrÃ£o em 'N'

                // ===== PARSE PATTERNS =====
                List<int> vertPattern = ParseVerticalPattern(_data.VerticalPattern, _data.PanelCount + 1);
                HashSet<int> doubleVerticalIndices = ParseDoubleVerticalIndices(_data.DoubleVerticalPattern);

                // ===== SPLIT NODES STRATEGY (Pre-calculation) =====
                List<TSG.Point> topNodesLeft = new List<TSG.Point>();
                List<TSG.Point> topNodesRight = new List<TSG.Point>();
                List<TSG.Point> bottomNodesLeft = new List<TSG.Point>();
                List<TSG.Point> bottomNodesRight = new List<TSG.Point>();

                TSG.Vector offsetDir = new TSG.Vector(_trussDirection);
                offsetDir.Normalize();

                for (int i = 0; i < topNodes.Count; i++)
                {
                    topNodesLeft.Add(new TSG.Point(topNodes[i]));
                    topNodesRight.Add(new TSG.Point(topNodes[i]));
                    bottomNodesLeft.Add(new TSG.Point(bottomNodes[i]));
                    bottomNodesRight.Add(new TSG.Point(bottomNodes[i]));

                    int vMode = (i < vertPattern.Count) ? vertPattern[i] : 1;
                    if (vMode == 2) // Double Vertical
                    {
                        // Get vertical profile width for split offset
                        string verticalProfile = "U120X40X2.25"; // Safe default

                        // Try to get the actual profile for this vertical
                        TrussMemberGroup vGroup = _data.WebGroups[2]; // Verticals 1 default
                        if (vGroup != null && !string.IsNullOrWhiteSpace(vGroup.ProfileIndices))
                        {
                            var setsStr = vGroup.ProfileIndices.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                            if (setsStr.Length > 0)
                            {
                                int sIdx = (i < setsStr.Length) ? i : setsStr.Length - 1;
                                if (int.TryParse(setsStr[sIdx], out int pIdx) && pIdx > 0 && pIdx <= _data.ProfileSets.Count)
                                {
                                    verticalProfile = _data.ProfileSets[pIdx - 1].Profile;
                                }
                            }
                        }

                        double profileWidth = GetProfileWidth(verticalProfile);
                        double halfWidth = profileWidth / 2.0;

                        // Shift Left
                        topNodesLeft[i].X -= offsetDir.X * halfWidth;
                        topNodesLeft[i].Y -= offsetDir.Y * halfWidth;
                        topNodesLeft[i].Z -= offsetDir.Z * halfWidth;
                        bottomNodesLeft[i].X -= offsetDir.X * halfWidth;
                        bottomNodesLeft[i].Y -= offsetDir.Y * halfWidth;
                        bottomNodesLeft[i].Z -= offsetDir.Z * halfWidth;

                        // Shift Right
                        topNodesRight[i].X += offsetDir.X * halfWidth;
                        topNodesRight[i].Y += offsetDir.Y * halfWidth;
                        topNodesRight[i].Z += offsetDir.Z * halfWidth;
                        bottomNodesRight[i].X += offsetDir.X * halfWidth;
                        bottomNodesRight[i].Y += offsetDir.Y * halfWidth;
                        bottomNodesRight[i].Z += offsetDir.Z * halfWidth;
                    }
                }




                // 3. MAIN CREATION LOOP
                for (int i = 0; i <= _data.PanelCount; i++)
                {
                    try
                    {
                        // ----- VERTICAL CREATION -----
                        int vMode = (i < vertPattern.Count) ? vertPattern[i] : 1;

                        // 1=Single, 2=Double Vertical
                        bool isDoubled = (vMode == 2);

                        if (vMode == 0)
                        {
                            // Skip creation (None)
                        }
                        else if (isDoubled)
                        {
                            // Double Vertical Creation
                            TSM.Beam vOrig = CreateWebBeam(topNodesRight[i], bottomNodesRight[i], true, "Vertical", i, i == 0, i == _data.PanelCount);
                            if (vOrig != null)
                            {
                                _createdObjects.Add(vOrig);
                            }

                            TSM.Beam vDupl = CreateWebBeam(topNodesLeft[i], bottomNodesLeft[i], true, "Vertical", i, i == 0, i == _data.PanelCount);
                            if (vDupl != null)
                            {
                                // Reverse rotation for the duplicate so they face each other
                                if (vDupl.Position != null)
                                {
                                    vDupl.Position.Rotation = GetOppositeRotation(vDupl.Position.Rotation);
                                    vDupl.Modify();
                                }
                                _createdObjects.Add(vDupl);
                            }
                        }
                        else
                        {
                            // Single Vertical Creation
                            TSM.Beam vSingle = CreateWebBeam(topNodes[i], bottomNodes[i], true, "Vertical", i, i == 0, i == _data.PanelCount);
                            if (vSingle != null)
                            {
                                _createdObjects.Add(vSingle);
                            }
                        }

                        // ----- DIAGONAL CREATION -----
                        if (i < _data.PanelCount)
                        {
                            bool createDiagonal = false;
                            bool diagAscending = false;
                            bool createCross = false;
                            double center = _data.PanelCount / 2.0;

                            // Model Logic
                            switch (_data.Model)
                            {
                                case GeometryModel.Model_1:
                                case GeometryModel.Model_2: diagAscending = (i % 2 == 0); createDiagonal = true; break;
                                case GeometryModel.Model_3:
                                case GeometryModel.Model_4: diagAscending = (i % 2 != 0); createDiagonal = true; break;
                                case GeometryModel.Model_5: diagAscending = false; createDiagonal = true; break;
                                case GeometryModel.Model_6: diagAscending = (i < center); createDiagonal = true; break;
                                case GeometryModel.Model_7: diagAscending = true; createDiagonal = true; break;
                                case GeometryModel.Model_8: createDiagonal = true; createCross = true; break;
                            }

                            // Manual Override
                            if (!string.IsNullOrWhiteSpace(_data.DiagonalPattern))
                            {
                                var parts = _data.DiagonalPattern.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                                if (parts.Length > 0)
                                {
                                    int idx = (i < parts.Length) ? i : parts.Length - 1;
                                    if (parts[idx] == "1") { diagAscending = true; createDiagonal = true; }
                                    else if (parts[idx] == "2") { diagAscending = false; createDiagonal = true; }
                                    else if (parts[idx] == "0") { createDiagonal = false; }
                                }
                            }

                            if (createDiagonal)
                            {
                                // NODE MEETING LOGIC: 
                                // If vertical i exists, use Right node. If missing (0), use Center node.
                                // If vertical i+1 exists, use Left node. If missing (0), use Center node.
                                int vModeStart = i < vertPattern.Count ? vertPattern[i] : 1;
                                int vModeEnd = (i + 1) < vertPattern.Count ? vertPattern[i + 1] : 1;

                                TSG.Point diagPointStartNode = diagAscending ? bottomNodes[i] : topNodes[i];
                                TSG.Point diagPointStartOffset = diagAscending ? bottomNodesRight[i] : topNodesRight[i];
                                TSG.Point diagPointStart = (vModeStart == 0) ? new TSG.Point(diagPointStartNode) : new TSG.Point(diagPointStartOffset);

                                TSG.Point diagPointEndNode = diagAscending ? topNodes[i + 1] : bottomNodes[i + 1];
                                TSG.Point diagPointEndOffset = diagAscending ? topNodesLeft[i + 1] : bottomNodesLeft[i + 1];
                                TSG.Point diagPointEnd = (vModeEnd == 0) ? new TSG.Point(diagPointEndNode) : new TSG.Point(diagPointEndOffset);

                                if (createCross)
                                {
                                    TSG.Point cross1StartNode = bottomNodes[i];
                                    TSG.Point cross1StartOffset = bottomNodesRight[i];
                                    TSG.Point cross1Start = (vModeStart == 0) ? cross1StartNode : cross1StartOffset;

                                    TSG.Point cross1EndNode = topNodes[i + 1];
                                    TSG.Point cross1EndOffset = topNodesLeft[i + 1];
                                    TSG.Point cross1End = (vModeEnd == 0) ? cross1EndNode : cross1EndOffset;

                                    TSM.Beam d1 = CreateWebBeam(cross1Start, cross1End, false, "Diagonal_X_A", i, false, false, vModeStart, vModeEnd);
                                    if (d1 != null) _createdObjects.Add(d1);

                                    TSG.Point cross2StartNode = topNodes[i];
                                    TSG.Point cross2StartOffset = topNodesRight[i];
                                    TSG.Point cross2Start = (vModeStart == 0) ? cross2StartNode : cross2StartOffset;

                                    TSG.Point cross2EndNode = bottomNodes[i + 1];
                                    TSG.Point cross2EndOffset = bottomNodesLeft[i + 1];
                                    TSG.Point cross2End = (vModeEnd == 0) ? cross2EndNode : cross2EndOffset;

                                    TSM.Beam d2 = CreateWebBeam(cross2Start, cross2End, false, "Diagonal_X_B", i, false, false, vModeStart, vModeEnd);
                                    if (d2 != null) _createdObjects.Add(d2);
                                }
                                else
                                {
                                    TSM.Beam diag = CreateWebBeam(diagPointStart, diagPointEnd, false, "Diagonal", i, false, false, vModeStart, vModeEnd);
                                    if (diag != null) _createdObjects.Add(diag);
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        throw new Exception($"Erro interno no Ã­ndice {i} (Vertical/Diagonal). Detalhe: {ex.Message}", ex);
                    }
                }
                // ===== LIMPEZA DE OBJETOS NÃO REUTILIZADOS =====
                foreach (var list in _reusableParts.Values)
                {
                    foreach (var unusedPart in list)
                    {
                        unusedPart.Delete();
                    }
                }
                _reusableParts.Clear();

                // ===== COMMIT DAS MUDANÇAS =====
                _model.CommitChanges();

                return _createdObjects;
            }
            catch (Exception ex)
            {
                throw new Exception($"Erro ao criar treliça: {ex.Message}", ex);
            }
        }



        /// <summary>
        /// Modifica uma treliÃ§a existente baseada em uma peÃ§a selecionada
        /// </summary>
        /// <param name="selectedObject">Qualquer peÃ§a da treliÃ§a</param>
        public void ModifyTruss(TSM.ModelObject selectedObject)
        {
            try
            {
                if (selectedObject == null) return;

                // 1. Identifica o ID da treliÃ§a
                string trussId = "";
                selectedObject.GetUserProperty(UDA_TRUSS_ID, ref trussId);

                if (string.IsNullOrEmpty(trussId))
                {
                    throw new Exception("O objeto selecionado nÃ£o possui as informaÃ§Ãµes de ID necessÃ¡rias.\n\n" +
                                      "Nota: SÃ³ Ã© possÃ­vel modificar treliÃ§as criadas com a nova versÃ£o (2025.1.0+).");
                }

                _data.TrussID = trussId;

                // 2. Localiza as peÃ§as mestras (banzos) para recuperar os pontos originais de lanÃ§amento
                // Precisamos disso pois a treliÃ§a Ã© paramÃ©trica baseada em 2 pontos
                TSG.Point startPoint = null;
                TSG.Point endPoint = null;

                // Busca todos os objetos do modelo com este ID (otimizaÃ§Ã£o: filtro por tipo/UDA se possÃ­vel)
                // Para simplificar, vamos iterar sobre os objetos selecionados ou buscar no modelo
                var enumerator = _model.GetModelObjectSelector().GetAllObjectsWithType(TSM.ModelObject.ModelObjectEnum.BEAM);
                List<TSM.Beam> existingParts = new List<TSM.Beam>();

                while (enumerator.MoveNext())
                {
                    if (enumerator.Current is TSM.Beam beam)
                    {
                        string partTrussId = "";
                        beam.GetUserProperty(UDA_TRUSS_ID, ref partTrussId);

                        if (partTrussId == trussId)
                        {
                            existingParts.Add(beam);

                            // Recupera pontos se for um banzo
                            string role = "";
                            beam.GetUserProperty(UDA_TRUSS_ROLE, ref role);

                            if (role == "BottomChord" && startPoint == null)
                            {
                                // Tenta recuperar das UDAs de geometria (preferÃ­vel)
                                double sx = -999999, sy = -999999, sz = -999999;
                                double ex = -999999, ey = -999999, ez = -999999;

                                bool hasSX = beam.GetUserProperty(UDA_TRUSS_GEOM + "_S_X", ref sx);
                                bool hasSY = beam.GetUserProperty(UDA_TRUSS_GEOM + "_S_Y", ref sy);
                                bool hasSZ = beam.GetUserProperty(UDA_TRUSS_GEOM + "_S_Z", ref sz);
                                bool hasEX = beam.GetUserProperty(UDA_TRUSS_GEOM + "_E_X", ref ex);
                                bool hasEY = beam.GetUserProperty(UDA_TRUSS_GEOM + "_E_Y", ref ey);
                                bool hasEZ = beam.GetUserProperty(UDA_TRUSS_GEOM + "_E_Z", ref ez);

                                // Verifica se TODAS as UDAs foram encontradas
                                bool hasGeometryUDAs = (hasSX && hasSY && hasSZ && hasEX && hasEY && hasEZ);

                                if (hasGeometryUDAs)
                                {
                                    startPoint = new TSG.Point(sx, sy, sz);
                                    endPoint = new TSG.Point(ex, ey, ez);
                                }
                                else
                                {
                                    // FALLBACK: Usa os pontos reais do banzo
                                    // IMPORTANTE: Precisamos reverter os offsets verticais que foram aplicados
                                    try
                                    {
                                        if (beam.StartPoint != null && beam.EndPoint != null)
                                        {
                                            double startOffsetZ = 0;
                                            double endOffsetZ = 0;

                                            // Tenta recuperar configuraÃ§Ãµes de offset das UDAs
                                            beam.GetUserProperty(UDA_PARAM_START_OFFSET, ref startOffsetZ);
                                            beam.GetUserProperty(UDA_PARAM_END_OFFSET, ref endOffsetZ);

                                            startPoint = new TSG.Point(
                                                beam.StartPoint.X,
                                                beam.StartPoint.Y,
                                                beam.StartPoint.Z - startOffsetZ);

                                            endPoint = new TSG.Point(
                                                beam.EndPoint.X,
                                                beam.EndPoint.Y,
                                                beam.EndPoint.Z - endOffsetZ);
                                        }
                                    }
                                    catch
                                    {
                                        // Se falhar, mantÃ©m null para gerar erro informativo
                                        startPoint = null;
                                        endPoint = null;
                                    }
                                }
                            }
                        }
                    }
                }

                // 3. Verifica duplicatas e consistÃªncia
                int bottomChordCount = 0;
                foreach (var part in existingParts)
                {
                    string role = "";
                    part.GetUserProperty(UDA_TRUSS_ROLE, ref role);
                    if (role == "BottomChord") bottomChordCount++;
                }

                if (bottomChordCount > 1)
                {
                    throw new Exception($"Erros de integridade: Foram encontradas {bottomChordCount} peÃ§as 'BottomChord' com o mesmo ID {trussId}.\n" +
                                      "Isso geralmente acontece quando uma treliÃ§a Ã© copiada manualmente no Tekla.\n" +
                                      "Para corrigir: Delete as cÃ³pias ou apenas uma delas e recrie via API.");
                }

                if (startPoint == null || endPoint == null)
                {
                    throw new Exception("NÃ£o foi possÃ­vel recuperar a geometria original da treliÃ§a.");
                }

                // 4. Coleta as peÃ§as existentes para reutilizaÃ§Ã£o ou limpeza
                _reusableParts.Clear();
                foreach (var part in existingParts)
                {
                    string role = "";
                    part.GetUserProperty(UDA_TRUSS_ROLE, ref role);

                    if (string.IsNullOrEmpty(role)) role = "UnknownMember";

                    if (!_reusableParts.ContainsKey(role))
                        _reusableParts[role] = new List<TSM.Beam>();

                    _reusableParts[role].Add(part);
                }

                // 4. Cria a nova treliÃ§a com os mesmos pontos mas dados novos
                CreateTruss(startPoint, endPoint);

                _model.CommitChanges();
            }
            catch (Exception ex)
            {
                throw new Exception($"Erro ao modificar treliÃ§a: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// Reposiciona uma treliÃ§a existente em novos pontos
        /// </summary>
        /// <param name="selectedObject">Objeto selecionado que faz parte da treliÃ§a</param>
        /// <param name="newStart">Novo ponto inicial</param>
        /// <param name="newEnd">Novo ponto final</param>
        public void RepositionTruss(TSM.ModelObject selectedObject, TSG.Point newStart, TSG.Point newEnd)
        {
            try
            {
                // 1. Valida e obtÃ©m o ID da treliÃ§a
                string trussId = "";
                selectedObject.GetUserProperty(UDA_TRUSS_ID, ref trussId);

                if (string.IsNullOrEmpty(trussId))
                    throw new Exception("Objeto nÃ£o possui FC_TRUSS_ID.");

                _data.TrussID = trussId;

                // 2. Coleta TODAS as peÃ§as da treliÃ§a
                var enumerator = _model.GetModelObjectSelector().GetAllObjectsWithType(TSM.ModelObject.ModelObjectEnum.BEAM);
                List<TSM.Beam> existingParts = new List<TSM.Beam>();

                while (enumerator.MoveNext())
                {
                    if (enumerator.Current is TSM.Beam beam)
                    {
                        string partTrussId = "";
                        beam.GetUserProperty(UDA_TRUSS_ID, ref partTrussId);

                        if (partTrussId == trussId)
                        {
                            existingParts.Add(beam);
                        }
                    }
                }

                // 3. Coleta para reutilizaÃ§Ã£o ou limpeza
                _reusableParts.Clear();
                foreach (var part in existingParts)
                {
                    string role = "";
                    part.GetUserProperty(UDA_TRUSS_ROLE, ref role);

                    if (string.IsNullOrEmpty(role)) role = "UnknownMember";

                    if (!_reusableParts.ContainsKey(role))
                        _reusableParts[role] = new List<TSM.Beam>();

                    _reusableParts[role].Add(part);
                }

                // 4. Recria a treliÃ§a nos NOVOS pontos
                CreateTruss(newStart, newEnd);

                _model.CommitChanges();
            }
            catch (Exception ex)
            {
                throw new Exception($"Erro ao reposicionar treliÃ§a: {ex.Message}", ex);
            }
        }

        private TSM.Position.PlaneEnum GetBasePlane()
        {
            switch (_data.Alignment)
            {
                case TrussAlignment.Front_A3: return TSM.Position.PlaneEnum.LEFT;
                case TrussAlignment.Back_A9: return TSM.Position.PlaneEnum.RIGHT;
                default: return TSM.Position.PlaneEnum.MIDDLE;
            }
        }

        /// <summary>
        /// Cria uma viga de banzo (viga horizontal principal da treliÃ§a).
        /// A treliÃ§a tem dois banzos: um superior (em cima) e um inferior (embaixo).
        /// </summary>
        /// <param name="start">Ponto onde a viga comeÃ§a</param>
        /// <param name="end">Ponto onde a viga termina</param>
        /// <param name="isTopChord">True = banzo superior, False = banzo inferior</param>
        /// <param name="role">Papel da viga na treliÃ§a</param>
        /// <returns>A viga criada, ou null se os pontos forem invÃ¡lidos</returns>
        private TSM.Beam CreateChordBeam(TSG.Point start, TSG.Point end, bool isTopChord, string role)
        {
            // Verifica se os pontos estÃ£o muito prÃ³ximos (menos de 100mm)
            // Se estiverem, nÃ£o cria a viga pois seria invÃ¡lida
            if (TSG.Distance.PointToPoint(start, end) < 0.1)
                return null;

            // Cria a viga
            TSM.Beam beam = new TSM.Beam(start, end);

            // ===== PROPRIEDADES DO PERFIL =====
            TrussProfileSet set = isTopChord ? _data.Chords[0] : _data.Chords[1];

            beam.Profile.ProfileString = set.Profile;
            beam.Material.MaterialString = set.Material;
            beam.Name = set.Name;
            beam.Class = set.Class;

            // ===== NUMERAÃ‡ÃƒO =====
            beam.PartNumber.Prefix = set.Prefix;
            beam.PartNumber.StartNumber = set.StartNo;
            beam.AssemblyNumber.Prefix = set.Prefix;
            beam.AssemblyNumber.StartNumber = set.StartNo;

            // ===== ALINHAMENTO (POSICIONAMENTO) =====
            // Depth: profundidade em relaÃ§Ã£o ao eixo da viga
            // Plane: posiÃ§Ã£o lateral (plano perpendicular ao eixo)
            // Rotation: rotaÃ§Ã£o da seÃ§Ã£o transversal

            beam.Position.Plane = GetBasePlane();

            if (IsIProfile(set.Profile))
            {
                // Para perfis I, ambos os banzos sÃ£o centralizados
                beam.Position.Rotation = isTopChord ? TSM.Position.RotationEnum.BACK : TSM.Position.RotationEnum.FRONT; // MantÃ©m rotaÃ§Ã£o padrÃ£o
                beam.Position.Depth = TSM.Position.DepthEnum.MIDDLE;
            }
            else if (isTopChord)
            {
                beam.Position.Rotation = TSM.Position.RotationEnum.BACK;
                beam.Position.Depth = TSM.Position.DepthEnum.BEHIND;
            }
            else
            {
                beam.Position.Rotation = TSM.Position.RotationEnum.FRONT;
                beam.Position.Depth = TSM.Position.DepthEnum.FRONT;
            }

            // Zera todos os offsets de posiÃ§Ã£o para os banzos
            beam.Position.PlaneOffset = 0.0;
            beam.Position.DepthOffset = 0.0;
            beam.Position.RotationOffset = 0.0;

            // ===== LÃ“GICA DE REÃšSO (GUID PERSISTENCE) =====
            if (_reusableParts.ContainsKey(role) && _reusableParts[role].Count > 0)
            {
                // Reutiliza o objeto existente modificando apenas suas propriedades
                TSM.Beam existingBeam = _reusableParts[role][0];
                _reusableParts[role].RemoveAt(0); // Remove o primeiro da lista (pop)

                existingBeam.StartPoint = start;
                existingBeam.EndPoint = end;
                existingBeam.Profile.ProfileString = beam.Profile.ProfileString;
                existingBeam.Material.MaterialString = beam.Material.MaterialString;
                existingBeam.Name = beam.Name;
                existingBeam.Class = beam.Class;
                existingBeam.Position = beam.Position;
                existingBeam.PartNumber = beam.PartNumber;
                existingBeam.AssemblyNumber = beam.AssemblyNumber;

                // Atualiza/Garante UDAs
                existingBeam.SetUserProperty(UDA_TRUSS_ID, _data.TrussID);
                existingBeam.SetUserProperty(UDA_TRUSS_ROLE, role);
                // Armazena pontos de REFERÃŠNCIA (originais), nÃ£o os pontos offset
                existingBeam.SetUserProperty(UDA_TRUSS_GEOM + "_S_X", _referenceStartPoint.X);
                existingBeam.SetUserProperty(UDA_TRUSS_GEOM + "_S_Y", _referenceStartPoint.Y);
                existingBeam.SetUserProperty(UDA_TRUSS_GEOM + "_S_Z", _referenceStartPoint.Z);
                existingBeam.SetUserProperty(UDA_TRUSS_GEOM + "_E_X", _referenceEndPoint.X);
                existingBeam.SetUserProperty(UDA_TRUSS_GEOM + "_E_Y", _referenceEndPoint.Y);
                existingBeam.SetUserProperty(UDA_TRUSS_GEOM + "_E_Z", _referenceEndPoint.Z);

                // Persiste parÃ¢metros da treliÃ§a
                SetTrussUDAs(existingBeam);

                existingBeam.Modify();
                return existingBeam;
            }

            // Insere a viga no modelo
            if (beam.Insert())
            {
                // ===== TAGS DE IDENTIFICAÃ‡ÃƒO (UDAs) =====
                // Definir UDAs APÃ“S o Insert e chamar Modify() para persistir no banco de dados
                beam.SetUserProperty(UDA_TRUSS_ID, _data.TrussID);
                beam.SetUserProperty(UDA_TRUSS_ROLE, role);

                // Armazena os pontos de REFERÃŠNCIA (originais) para poder modificar a geometria depois
                // IMPORTANTE: Armazena os pontos SEM offset vertical para evitar offset cumulativo
                beam.SetUserProperty(UDA_TRUSS_GEOM + "_S_X", _referenceStartPoint.X);
                beam.SetUserProperty(UDA_TRUSS_GEOM + "_S_Y", _referenceStartPoint.Y);
                beam.SetUserProperty(UDA_TRUSS_GEOM + "_S_Z", _referenceStartPoint.Z);
                beam.SetUserProperty(UDA_TRUSS_GEOM + "_E_X", _referenceEndPoint.X);
                beam.SetUserProperty(UDA_TRUSS_GEOM + "_E_Y", _referenceEndPoint.Y);
                beam.SetUserProperty(UDA_TRUSS_GEOM + "_E_Z", _referenceEndPoint.Z);

                // Persiste parÃ¢metros da treliÃ§a
                SetTrussUDAs(beam);

                beam.Modify();
                return beam;
            }

            return null;
        }

        /// <summary>
        /// Cria uma viga interna da treliÃ§a (montante vertical ou diagonal inclinada).
        /// Montantes: vigas verticais que conectam banzo superior ao inferior.
        /// Diagonais: vigas inclinadas que formam o padrÃ£o em 'N'.
        /// </summary>
        /// <param name="start">Ponto onde a viga comeÃ§a</param>
        /// <param name="end">Ponto onde a viga termina</param>
        /// <param name="isVertical">True = montante vertical, False = diagonal inclinada</param>
        /// <param name="role">Papel da viga na treliÃ§a</param>
        /// <param name="useChordProfile">True = usar perfil robusto do banzo (para extremidades)</param>
        /// <param name="isFirstVertical">Indica se Ã© o primeiro montante (inÃ­cio)</param>
        /// <param name="isLastVertical">Indica se Ã© o Ãºltimo montante (final)</param>
        /// <returns>A viga criada, ou null se os pontos forem invÃ¡lidos</returns>
        private TSM.Beam CreateWebBeam(TSG.Point start, TSG.Point end, bool isVertical, string role, int elementIndex, bool isFirstVertical = false, bool isLastVertical = false, int vModeStart = 1, int vModeEnd = 1)
        {
            // Verifica se os pontos estÃ£o muito prÃ³ximos (menos de 100mm)
            if (TSG.Distance.PointToPoint(start, end) < 0.1)
                return null;

            TrussProfileSet set;
            TrussMemberGroup group;

            if (isVertical)
            {
                if (isFirstVertical || isLastVertical)
                {
                    group = _data.WebGroups[2]; // Verticals 2 (End)
                    set = ResolveSettings(group.ProfileIndices, isLastVertical ? 1 : 0);
                }
                else
                {
                    group = _data.WebGroups[1]; // Verticals 1 (Internal)
                    set = ResolveSettings(group.ProfileIndices, elementIndex);
                }
            }
            else
            {
                group = _data.WebGroups[0]; // Diagonals (All)
                set = ResolveSettings(group.ProfileIndices, elementIndex);
            }

            if (set == null || string.IsNullOrEmpty(set.Profile)) return null;

            // Cria a viga
            TSM.Beam beam = new TSM.Beam(start, end);
            beam.Profile.ProfileString = set.Profile;
            beam.Material.MaterialString = set.Material;
            beam.Name = set.Name;
            beam.Class = set.Class;
            beam.PartNumber.Prefix = set.Prefix;
            beam.PartNumber.StartNumber = set.StartNo;

            // Assembly numbering follows part numbering for simplicity in this tool
            beam.AssemblyNumber.Prefix = beam.PartNumber.Prefix;
            beam.AssemblyNumber.StartNumber = beam.PartNumber.StartNumber;

            // ##### ALINHAMENTO (POSICIONAMENTO) #####
            beam.Position.Depth = TSM.Position.DepthEnum.MIDDLE;
            beam.Position.Plane = GetBasePlane();
            beam.Position.Rotation = TSM.Position.RotationEnum.FRONT;

            // Diagonais: Boca para o banzo inferior (local Z+)
            if (!isVertical)
            {
                beam.Position.Rotation = TSM.Position.RotationEnum.BACK;
            }

            // Ajustes especÃ­ficos para montantes (U-Profile face inwards & Face 2 alignment)
            if (isVertical)
            {
                // Reinicia posiÃ§Ãµes para garantir pureza da lÃ³gica
                beam.Position.Rotation = TSM.Position.RotationEnum.FRONT;
                beam.Position.RotationOffset = 0.0;
                beam.Position.Depth = TSM.Position.DepthEnum.MIDDLE;
                beam.Position.Plane = GetBasePlane();

                // TolerÃ¢ncia aumentada para detectar eixos puros
                double eps = 0.5;
                bool isCentral = !isFirstVertical && !isLastVertical;

                if (Math.Abs(_trussDirection.Y) < eps) // Eixo X puro
                {
                    if (_trussDirection.X > 0) // X+
                    {
                        if (isFirstVertical || isCentral) { beam.Position.Rotation = TSM.Position.RotationEnum.FRONT; }
                        if (isFirstVertical) { beam.Position.Depth = TSM.Position.DepthEnum.FRONT; }
                        if (isLastVertical) { beam.Position.Rotation = TSM.Position.RotationEnum.BACK; beam.Position.Depth = TSM.Position.DepthEnum.BEHIND; }
                    }
                    else // X-
                    {
                        if (isFirstVertical || isCentral) { beam.Position.Rotation = TSM.Position.RotationEnum.BACK; }
                        if (isFirstVertical) { beam.Position.Depth = TSM.Position.DepthEnum.BEHIND; }
                        if (isLastVertical) { beam.Position.Rotation = TSM.Position.RotationEnum.FRONT; beam.Position.Depth = TSM.Position.DepthEnum.FRONT; }
                    }
                }
                else if (Math.Abs(_trussDirection.X) < eps) // Eixo Y puro
                {
                    if (_trussDirection.Y > 0) // Y+
                    {
                        if (isFirstVertical || isCentral) { beam.Position.Rotation = TSM.Position.RotationEnum.BELOW; }
                        if (isFirstVertical) { beam.Position.Plane = TSM.Position.PlaneEnum.LEFT; }
                        if (isLastVertical) { beam.Position.Rotation = TSM.Position.RotationEnum.TOP; beam.Position.Plane = TSM.Position.PlaneEnum.RIGHT; }
                    }
                    else // Y-
                    {
                        if (isFirstVertical || isCentral) { beam.Position.Rotation = TSM.Position.RotationEnum.TOP; }
                        if (isFirstVertical) { beam.Position.Plane = TSM.Position.PlaneEnum.RIGHT; }
                        if (isLastVertical) { beam.Position.Rotation = TSM.Position.RotationEnum.BELOW; beam.Position.Plane = TSM.Position.PlaneEnum.LEFT; }
                    }
                }
                else // Caso Diagonal (Refinado por Quadrante conforme feedback)
                {
                    double trussAngle = Math.Atan2(_trussDirection.Y, _trussDirection.X) * 180.0 / Math.PI;
                    double theta = 90.0 - trussAngle;
                    double absTheta = Math.Abs(theta);

                    // Somente o Quadrante 2 (X negativo e Y positivo) requer o sinal negativo 
                    // para a boca do perfil ficar para dentro conforme testes manuais.
                    double unifiedOffset = (_trussDirection.X < 0 && _trussDirection.Y > 0) ? -absTheta : absTheta;

                    if (isFirstVertical || isCentral)
                    {
                        beam.Position.Rotation = TSM.Position.RotationEnum.BELOW;
                        beam.Position.RotationOffset = unifiedOffset;
                        if (isFirstVertical) { beam.Position.Plane = TSM.Position.PlaneEnum.LEFT; }
                    }

                    if (isLastVertical)
                    {
                        beam.Position.Rotation = TSM.Position.RotationEnum.TOP;
                        beam.Position.Plane = TSM.Position.PlaneEnum.RIGHT;
                        beam.Position.RotationOffset = unifiedOffset;
                    }
                }
            }

            // Aplica offset Dx nas pontas dos montantes para evitar colisÃ£o com mesas
            if (isVertical && _data.VerticalEndOffset > 0)
            {
                beam.StartPointOffset.Dx = _data.VerticalEndOffset;   // Positivo no inÃ­cio
                beam.EndPointOffset.Dx = -_data.VerticalEndOffset;    // Negativo no final
            }

            // Aplica offset geomÃ©trico nas diagonais - MOTOR DE GEOMETRIA COMPUTACIONAL (DiagonalGeometry.cs)
            if (!isVertical && _data.DiagonalEndOffset > 0)
            {
                // 1. Dimensões dos Banzos (Chords) e Suas Faces Internas
                string topProf = _data.Chords[0].Profile;
                string bottomProf = _data.Chords[1].Profile;
                double H_chord_top = GetProfileHeight(topProf);
                double H_chord_bottom = GetProfileHeight(bottomProf);

                // Distância do Eixo até a Face Interna (depende do DepthEnum e Rotation)
                // Se for Perfil I, consideramos H/2. Para outros (L, U, RHS), assumimos o eixo como face (0) por enquanto.
                double distToTopFace = IsIProfile(topProf) ? H_chord_top / 2.0 : 0.0;
                double distToBottomFace = IsIProfile(bottomProf) ? H_chord_bottom / 2.0 : 0.0;

                // 2. Parâmetros de Entrada (NODAIS -> VOID)
                double W_nodes = TSG.Distance.PointToPoint(_bottomNodes[elementIndex], _bottomNodes[elementIndex + 1]);
                double H_axis_start = _topNodes[elementIndex].Z - _bottomNodes[elementIndex].Z;

                // Inclinações Reais das Cordas (Vertical/Horizontal)
                double inc_top = (_topNodes[elementIndex + 1].Z - _topNodes[elementIndex].Z) / W_nodes;
                double inc_bottom = (_bottomNodes[elementIndex + 1].Z - _bottomNodes[elementIndex].Z) / W_nodes;

                double distSideStart = 0;
                if (vModeStart == 1) distSideStart = GetProfileWidth(GetVerticalProfileForIndex(elementIndex)) / 2.0;
                else if (vModeStart == 2) distSideStart = GetProfileWidth(GetVerticalProfileForIndex(elementIndex));

                double distSideEnd = 0;
                if (vModeEnd == 1) distSideEnd = GetProfileWidth(GetVerticalProfileForIndex(elementIndex + 1)) / 2.0;
                else if (vModeEnd == 2) distSideEnd = GetProfileWidth(GetVerticalProfileForIndex(elementIndex + 1));

                // Dimensões do VÃO LIVRE (VOID) - Altura exata onde começa o vão (na face do montante)
                double H_start_void = H_axis_start + (distSideStart * (inc_top - inc_bottom)) - distToTopFace - distToBottomFace;

                // Dimensões do VÃO LIVRE (VOID)
                double W_void = W_nodes - distSideStart - distSideEnd;

                double w_diagonal = GetProfileProperty(set.Profile, "HEIGHT"); // Usamos HEIGHT como "largura" no plano da treliça
                double folga_g = _data.DiagonalEndOffset;

                // Identifica se é Ascendente (/) ou Descendente (\) para orientar a busca
                TSG.Vector originalV = new TSG.Vector(end - start);
                bool ascending = originalV.Z > 0;

                // 3. Chamada ao Especialista em Geometria (VERSÃO DUAL-SLOPE)
                var geoResult = DiagonalGeometry.Calculate(W_void, H_start_void, inc_top, inc_bottom, w_diagonal, folga_g, ascending);

                if (geoResult.Success)
                {
                    // 4. Aplicação dos Resultados (Conversão Local -> Global)
                    double L = geoResult.Length;
                    double angleRad = geoResult.Angle * Math.PI / 180.0;

                    TSG.Vector horizDir = new TSG.Vector(end.X - start.X, end.Y - start.Y, 0).GetNormal();

                    // CG Global: Começa no ponto do eixo, caminha até o início do vão, sobe até a face (inclinada) e adiciona o CG local
                    TSG.Point nodeAxisStart = _bottomNodes[elementIndex];
                    double zAtVoidStart = nodeAxisStart.Z + (distSideStart * inc_bottom) + distToBottomFace;
                    double cgZ = zAtVoidStart + geoResult.CG_Y_Void;

                    TSG.Point cgGlobal = new TSG.Point(
                        nodeAxisStart.X + horizDir.X * (distSideStart + geoResult.CG_X_Void),
                        nodeAxisStart.Y + horizDir.Y * (distSideStart + geoResult.CG_X_Void),
                        cgZ
                    );

                    // Vetor Direção da Diagonal
                    TSG.Vector diagDir = new TSG.Vector(
                        horizDir.X * Math.Cos(angleRad),
                        horizDir.Y * Math.Cos(angleRad),
                        Math.Sin(angleRad)
                    );

                    double halfL = L / 2.0;
                    start = new TSG.Point(cgGlobal.X - diagDir.X * halfL, cgGlobal.Y - diagDir.Y * halfL, cgGlobal.Z - diagDir.Z * halfL);
                    end = new TSG.Point(cgGlobal.X + diagDir.X * halfL, cgGlobal.Y + diagDir.Y * halfL, cgGlobal.Z + diagDir.Z * halfL);
                }

                beam.StartPoint = start;
                beam.EndPoint = end;
            }

            // ===== LÃ“GICA DE REÃšSO (GUID PERSISTENCE) =====
            if (_reusableParts.ContainsKey(role) && _reusableParts[role].Count > 0)
            {
                // Reutiliza o objeto existente modificando apenas suas propriedades
                TSM.Beam existingBeam = _reusableParts[role][0];
                _reusableParts[role].RemoveAt(0); // Remove o primeiro da lista (pop)

                existingBeam.StartPoint = start;
                existingBeam.EndPoint = end;
                existingBeam.Profile.ProfileString = beam.Profile.ProfileString;
                existingBeam.Material.MaterialString = beam.Material.MaterialString;
                existingBeam.Name = beam.Name;
                existingBeam.Class = beam.Class;
                existingBeam.Position = beam.Position;
                existingBeam.PartNumber = beam.PartNumber;
                existingBeam.AssemblyNumber = beam.AssemblyNumber;

                // Atualiza/Garante UDAs
                existingBeam.SetUserProperty(UDA_TRUSS_ID, _data.TrussID);
                existingBeam.SetUserProperty(UDA_TRUSS_ROLE, role);

                // Persiste parÃ¢metros da treliÃ§a
                SetTrussUDAs(existingBeam);

                existingBeam.Modify();
                return existingBeam;
            }

            // Insere a viga no modelo
            if (beam.Insert())
            {
                // ===== TAGS DE IDENTIFICAÃ‡ÃƒO (UDAs) =====
                // Definir UDAs APÃ“S o Insert e chamar Modify() para persistir no banco de dados
                beam.SetUserProperty(UDA_TRUSS_ID, _data.TrussID);
                beam.SetUserProperty(UDA_TRUSS_ROLE, role);

                // Persiste parÃ¢metros da treliÃ§a
                SetTrussUDAs(beam);

                beam.Modify();
                return beam;
            }

            return null;
        }

        /// <summary>
        /// Aplica todos os parÃ¢metros da treliÃ§a como UDAs no objeto.
        /// Isso permite recuperar a configuraÃ§Ã£o ao selecionar a peÃ§a.
        /// </summary>
        private void SetTrussUDAs(TSM.Beam beam)
        {
            beam.SetUserProperty(UDA_PARAM_HEIGHT, _data.Height);
            beam.SetUserProperty(UDA_PARAM_HEIGHT2, _data.Height2);
            beam.SetUserProperty(UDA_PARAM_SLOPE_ANGLE, _data.SlopeAngle);
            beam.SetUserProperty(UDA_PARAM_USE_ANGLE, _data.UseAngleForSlope ? 1 : 0);
            beam.SetUserProperty(UDA_PARAM_PANELS, _data.PanelCount);
            beam.SetUserProperty(UDA_PARAM_ALIGNMENT, (int)_data.Alignment);
            beam.SetUserProperty(UDA_PARAM_VERT_ALIGN, (int)_data.VerticalAlignment);
            beam.SetUserProperty(UDA_PARAM_MODEL, (int)_data.Model);
            beam.SetUserProperty(UDA_PARAM_START_OFFSET, _data.StartOffset);
            beam.SetUserProperty(UDA_PARAM_END_OFFSET, _data.EndOffset);
            beam.SetUserProperty(UDA_PARAM_VERT_END_OFFSET, _data.VerticalEndOffset);
            beam.SetUserProperty(UDA_PARAM_DIAG_END_OFFSET, _data.DiagonalEndOffset);
            beam.SetUserProperty(UDA_PARAM_CUSTOM_SPACING, _data.CustomSpacing);
            beam.SetUserProperty(UDA_PARAM_DIAG_PATTERN, _data.DiagonalPattern);
            beam.SetUserProperty(UDA_PARAM_VERT_PATTERN, _data.VerticalPattern);
            beam.SetUserProperty(UDA_PARAM_DOUBLE_VERTS, _data.DoubleVerticalPattern);

            // Chords
            for (int i = 0; i < 2; i++)
            {
                string prefix = $"FC_TR_CHORD{i + 1}_";
                beam.SetUserProperty(prefix + "PROF", _data.Chords[i].Profile);
                beam.SetUserProperty(prefix + "MAT", _data.Chords[i].Material);
                beam.SetUserProperty(prefix + "PRE", _data.Chords[i].Prefix);
                beam.SetUserProperty(prefix + "ST", _data.Chords[i].StartNo);
                beam.SetUserProperty(prefix + "NAME", _data.Chords[i].Name);
                beam.SetUserProperty(prefix + "CLS", _data.Chords[i].Class);
            }

            // Sets
            for (int i = 0; i < 7; i++)
            {
                string prefixSet = $"FC_TR_SET{i + 1}_";
                beam.SetUserProperty(prefixSet + "PROF", _data.ProfileSets[i].Profile);
                beam.SetUserProperty(prefixSet + "MAT", _data.ProfileSets[i].Material);
                beam.SetUserProperty(prefixSet + "PRE", _data.ProfileSets[i].Prefix);
                beam.SetUserProperty(prefixSet + "ST", _data.ProfileSets[i].StartNo);
                beam.SetUserProperty(prefixSet + "NAME", _data.ProfileSets[i].Name);
                beam.SetUserProperty(prefixSet + "CLS", _data.ProfileSets[i].Class);
            }

            // Web Groups
            for (int i = 0; i < 3; i++)
            {
                string prefixWeb = $"FC_TR_WEB{i + 1}_";
                beam.SetUserProperty(prefixWeb + "IDX", _data.WebGroups[i].ProfileIndices);
                beam.SetUserProperty(prefixWeb + "TWIN", _data.WebGroups[i].IsTwin);
                beam.SetUserProperty(prefixWeb + "TYPE", _data.WebGroups[i].TwinType);
                beam.SetUserProperty(prefixWeb + "CLEAR", _data.WebGroups[i].Clearance);
            }
        }

        /// <summary>
        /// Resolve as configuraÃ§Ãµes de uma peÃ§a baseada no Ã­ndice e na string de Ã­ndices.
        /// </summary>
        private TrussProfileSet ResolveSettings(string indexString, int elementIndex)
        {
            // Defensive: ensure ProfileSets exists and has items
            if (_data.ProfileSets == null || _data.ProfileSets.Count == 0) return null;

            if (string.IsNullOrWhiteSpace(indexString))
                return _data.ProfileSets[0];

            var indices = indexString.Split(new[] { ' ', ';' }, StringSplitOptions.RemoveEmptyEntries);
            if (indices.Length == 0)
                return _data.ProfileSets[0];

            // Pega o Ã­ndice correto ou o Ãºltimo disponÃ­vel
            string idxStr = (elementIndex < indices.Length) ? indices[elementIndex] : indices[indices.Length - 1];

            if (int.TryParse(idxStr, out int idx))
            {
                // idx 1-7 maps to ProfileSets[0-6]
                if (idx >= 1 && idx <= _data.ProfileSets.Count)
                    return _data.ProfileSets[idx - 1];
            }

            return _data.ProfileSets[0];
        }

        /// <summary>
        /// Parse double vertical indices from user input (1-based) and convert to 0-based HashSet
        /// Example: "4 5" â†’ {3, 4}
        /// </summary>
        private HashSet<int> ParseDoubleVerticalIndices(string pattern)
        {
            var indices = new HashSet<int>();
            if (string.IsNullOrWhiteSpace(pattern)) return indices;

            var parts = pattern.Split(new[] { ' ', ';', ',' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var part in parts)
            {
                if (int.TryParse(part, out int idx) && idx >= 1)  // 1-based user input
                {
                    indices.Add(idx - 1);  // Convert to 0-based for internal use
                }
            }
            return indices;
        }

        /// <summary>
        /// Extract profile width from profile string
        /// </summary>
        private double GetProfileWidth(string profileString)
        {
            return GetProfileProperty(profileString, "WIDTH");
        }

        /// <summary>
        /// Extract profile height from profile string
        /// </summary>
        private double GetProfileHeight(string profileString)
        {
            return GetProfileProperty(profileString, "HEIGHT");
        }

        /// <summary>
        /// Get opposite rotation for duplicate vertical
        /// </summary>
        private TSM.Position.RotationEnum GetOppositeRotation(TSM.Position.RotationEnum current)
        {
            switch (current)
            {
                case TSM.Position.RotationEnum.FRONT:
                    return TSM.Position.RotationEnum.BACK;
                case TSM.Position.RotationEnum.BACK:
                    return TSM.Position.RotationEnum.FRONT;
                case TSM.Position.RotationEnum.TOP:
                    return TSM.Position.RotationEnum.BELOW;
                case TSM.Position.RotationEnum.BELOW:
                    return TSM.Position.RotationEnum.TOP;
                default:
                    return current;
            }
        }

        /// <summary>
        /// Retorna a lista de objetos criados na última execução
        /// </summary>
        public List<TSM.ModelObject> GetCreatedObjects()
        {
            return _createdObjects;
        }

        /// <summary>
        /// Obtem uma propriedade numerica de um perfil do catalogo ou via parse de string (fallback).
        /// </summary>
        public static double GetProfileProperty(string profileString, string propertyName)
        {
            if (string.IsNullOrEmpty(profileString)) return 0.0;
            return ParseProfileFallback(profileString, propertyName);
        }

        /// <summary>
        /// Parseia string de espacamento customizado
        /// Formato: "1500 2*2000 1500" ou "1500 2000 1500"
        /// </summary>
        private List<double> ParseCustomSpacing(string spacingString, int requiredCount)
        {
            var spacings = new List<double>();
            if (string.IsNullOrWhiteSpace(spacingString)) return spacings;

            var parts = spacingString.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var part in parts)
            {
                if (part.Contains("*"))
                {
                    var subparts = part.Split('*');
                    if (subparts.Length == 2 && int.TryParse(subparts[0], out int count) && double.TryParse(subparts[1], out double value) && value > 0)
                    {
                        for (int i = 0; i < count; i++) spacings.Add(value);
                    }
                }
                else if (double.TryParse(part, out double value) && value > 0)
                {
                    spacings.Add(value);
                }
            }
            if (spacings.Count > 0 && spacings.Count < requiredCount)
            {
                double lastValue = spacings[spacings.Count - 1];
                while (spacings.Count < requiredCount) spacings.Add(lastValue);
            }
            if (spacings.Count > requiredCount) spacings = spacings.Take(requiredCount).ToList();
            return spacings;
        }

        private bool IsIProfile(string profileName)
        {
            try
            {
                var libraryProfile = new Tekla.Structures.Catalogs.LibraryProfileItem();
                libraryProfile.ProfileName = profileName;
                if (libraryProfile.Select())
                {
                    return libraryProfile.ProfileItemType == Tekla.Structures.Catalogs.ProfileItem.ProfileItemTypeEnum.PROFILE_I;
                }
            }
            catch { }
            string p = profileName.ToUpper();
            return p.StartsWith("I") || p.StartsWith("W") || p.StartsWith("VS") || p.StartsWith("HEA") || p.StartsWith("IPE");
        }

        private string GetVerticalProfileForIndex(int index)
        {
            string profile = "U120X40X2.25"; // Default
            TrussMemberGroup vGroup = _data.WebGroups[1];
            if (vGroup != null && !string.IsNullOrWhiteSpace(vGroup.ProfileIndices))
            {
                var parts = vGroup.ProfileIndices.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length > 0)
                {
                    int pIdxInStr = (index < parts.Length) ? index : parts.Length - 1;
                    if (int.TryParse(parts[pIdxInStr], out int pIdx) && pIdx > 0 && pIdx <= _data.ProfileSets.Count)
                    {
                        profile = _data.ProfileSets[pIdx - 1].Profile;
                    }
                }
            }
            return profile;
        }

        private static double ParseProfileFallback(string profile, string prop)
        {
            if (string.IsNullOrWhiteSpace(profile)) return 0.0;
            string p = profile.ToUpper().Trim();

            // HEA, IPE, W, VS, I -> Number IS Height
            if (p.StartsWith("HEA") || p.StartsWith("HEB") || p.StartsWith("IPE") || p.StartsWith("W") || p.StartsWith("VS") || (p.StartsWith("I") && !p.Contains("X")))
            {
                string digits = "";
                bool started = false;
                foreach (char c in p)
                {
                    if (char.IsDigit(c) || c == '.' || c == ',') { digits += c; started = true; }
                    else if (started) break;
                }
                if (double.TryParse(digits.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double val))
                {
                    if (prop == "HEIGHT" || prop == "H" || prop == "PROFILE_HEIGHT") return val;
                    if (prop == "WIDTH" || prop == "B" || prop == "FLANGE_WIDTH_1") return val * 0.8;
                }
            }

            // L50X50X5 or 50X50X5
            string cleaned = p;
            if (p.StartsWith("L") || p.StartsWith("U") || p.StartsWith("C") || p.StartsWith("RHS") || p.StartsWith("SHS"))
            {
                int prefixLen = p.StartsWith("RHS") || p.StartsWith("SHS") ? 3 : 1;
                cleaned = p.Substring(prefixLen);
            }

            var parts = cleaned.Split(new[] { 'X', 'x', '*', '-', '.' }, StringSplitOptions.RemoveEmptyEntries);
            if (prop == "HEIGHT" || prop == "H" || prop == "PROFILE_HEIGHT")
            {
                if (parts.Length >= 1 && double.TryParse(parts[0].Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double h)) return h;
            }
            if (prop == "WIDTH" || prop == "B" || prop == "FLANGE_WIDTH_1")
            {
                if (parts.Length >= 2 && double.TryParse(parts[1].Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double w)) return w;
                if (parts.Length == 1 && double.TryParse(parts[0].Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double h)) return h;
            }
            if (prop == "THICKNESS" || prop == "T" || prop == "PLATE_THICKNESS")
            {
                if (parts.Length >= 3 && double.TryParse(parts[2].Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double t)) return t;
                if (parts.Length == 2 && double.TryParse(parts[1].Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double t2)) return t2;
            }

            return 0.0;
        }

        private List<int> ParseVerticalPattern(string pattern, int expectedCount)
        {
            var result = new List<int>();
            // 1. Initialize all as 1 (Single)
            for (int i = 0; i < expectedCount; i++) result.Add(1);

            // 2. Apply Double Vertical Pattern (if listed there, set to 2)
            HashSet<int> doubleIndices = ParseDoubleVerticalIndices(_data.DoubleVerticalPattern);
            foreach (int idx in doubleIndices)
            {
                if (idx >= 0 && idx < result.Count) result[idx] = 2;
            }

            // 3. Apply Suppression Pattern (set to 0 if listed)
            if (string.IsNullOrWhiteSpace(pattern)) return result;

            var parts = pattern.Split(new[] { ' ', ';', ',' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var part in parts)
            {
                if (int.TryParse(part, out int val))
                {
                    if (val == 0) // Delete ALL
                    {
                        for (int k = 0; k < result.Count; k++) result[k] = 0;
                    }
                    else if (val == -1) // Delete INTERNALS
                    {
                        for (int k = 1; k < result.Count - 1; k++) result[k] = 0;
                    }
                    else if (val == -2) // Delete EXTERNALS (Start and End)
                    {
                        if (result.Count > 0) result[0] = 0;
                        if (result.Count > 1) result[result.Count - 1] = 0;
                    }
                    else if (val >= 1) // Delete by 1-based sequence index
                    {
                        int targetIdx = val - 1;
                        if (targetIdx >= 0 && targetIdx < result.Count) result[targetIdx] = 0;
                    }
                }
            }
            return result;
        }
    }
}

