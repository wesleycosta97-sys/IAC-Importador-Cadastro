// Dados simulados do AX (apenas ilustrativos, conforme exemplos da especificação)
window.IAC_DATA = {
  depositos: [
    ["A01", "ALMOXARIFADO CENTRAL", true],
    ["A02", "MATERIAL DE CONSUMO", false],
    ["A03", "ITENS MEGA-ESTOQUE ESTRATÉGICO", false],
    ["A05", "PATRIMONIO/IMOBLIZADOS", false],
    ["A07", "BRINDES/BONIFICAÇÃO/DOAÇÃO/TESTE DESTRUTIVO", false],
    ["A99", "ITENS NÃO CONFORMES IMPROPRIOS PARA USO", false],
    ["CA1", "PEÇAS CALDEIRARIA", true],
    ["CA2", "KANBAN FIXADORES MPL'S", true],
    ["CD1", "PECAS CALDEIRARIA", true],
    ["CD2", "ENTRADA DA PINTURA", true],
    ["CD3", "ITENS LIBERADOS P/ ESTOQUE UN_SC", true],
    ["CD4", "ITENS SEMIACABADOS UN_PSP", true],
    ["E01", "EXPEDICAO-PRODUCAO", true],
    ["E02", "EXPEDICAO-ITENS DE CONSUMO", true],
    ["E03", "ITENS SECADORES", true],
    ["EXPO", "DISPOSICAO", false],
    ["MT1", "MONTAGEM", true],
    ["P04", "MATÉRIA-PRIMA PRODUÇÃO", true],
    ["S01", "MÃO DE OBRA / SERVIÇOS", true],
    ["TR1", "TRIANGULAÇAO E INDUSTRIALIZAÇÃO", true],
    ["TR1_MG", "TRIANGULAÇAO E INDUSTRIALIZAÇÃO", true]
  ],
  depositosNovosAX: [["CD5", "ITENS AGUARDANDO INSPEÇÃO"]],
  modelos: [
    ["00-REVENDA-NOVOS DPS", false], ["00-REVENDA-USADOS", false],
    ["01-MP-CAIXA ROLAMENTO", false], ["01-MP-CHAPA ACO CONF MEDIDAS", false],
    ["01-MP-CHAPAS-PERFIS INTEIROS", false], ["01-MP-COMP ELETRICOS S/ LOTE", false],
    ["01-MP-ESTRUTURAS METALICAS", false], ["01-MP-TINTAS", false], ["02-EMBALAGEM", false],
    ["03-PROD PROCESSO-ALUMINIO", true], ["03-PROD PROCESSO-BORRACHA", true],
    ["03-PROD PROCESSO-COMP ACO", true], ["03-PROD PROCESSO-FUNDIDO ACO", true],
    ["03-PROD PROCESSO-MPL", true], ["03-PROD PROCESSO-PLASTICOS", true],
    ["03-PROD PROCESSO-SECADORES", true]
  ],
  modelosNovosAX: ["03-PROD PROCESSO-INOX"],
  grupos: [
    ["00", "MERCADORIA P REVENDA", false], ["01", "MATÉRIA PRIMA", false],
    ["02", "EMBALAGEM", false], ["03", "PRODUTO EM PROCESSO", true],
    ["04", "PRODUTO ACABADO", false], ["05", "SUBPRODUTO", false],
    ["06", "PRODUTO INTERMEDIÁRIO", false], ["07", "MATERIAL DE USO E CONSUMO", false],
    ["08", "ATIVO IMOBILIZADO", false], ["09", "SERVIÇOS", false],
    ["10", "OUT INSUMOS - INTANGÍVEL", false]
  ],
  tiposLinha: [["Fornecimento vinculado", true], ["Item", true], ["Fornecedor", false], ["Fantasma", true]],
  operacoesSucata: [["12", "CORTE DE PERFIS / BARRAS", true], ["10", "CORTE DE CHAPAS", false], ["14", "PEÇAS PLÁSTICAS", false], ["15", "PEÇAS SOB MEDIDA", false]],
  sucataCategoria: [
    ["ACO CARB CORTADAS SOB MEDIDA", null], ["ACO CARB ESTRUTURAIS", null],
    ["BARRAS ROSCADAS", 10], ["CANTONEIRAS", 10], ["CHATAS", 10], ["CONDUCAO", 10],
    ["ESTRUTURAIS", 10], ["I", 10], ["INDUSTRIAIS", 10], ["PRECISAO", 10],
    ["QUADRADAS", 10], ["REDONDAS FORJADAS", null], ["REDONDAS LAMINADAS", 10],
    ["REDONDAS TREFILADAS ACO CARB", 10], ["REDONDAS TREFILADAS INOX", 10],
    ["TRILHOS E ACESSORIOS", null], ["U", 10], ["W - H - HP", 10]
  ],
  diametroLimite: 3,
  matriz: [
    ["CD1", "A01", 920, "", "Item"], ["CD1", "CD1", 930, "Concluir", "Fantasma"], ["CD1", "P04", "MP", "Concluir", "Item"],
    ["MT1", "A01", 940, "", "Item"], ["MT1", "CD1", 950, "Concluir", "Fantasma"], ["MT1", "MT1", 950, "Concluir", "Fantasma"],
    ["MT1", "P04", "MP", "Concluir", "Item"], ["MT1", "S01", 300, "", "Item"],
    ["E01", "A01", 960, "", "Item"], ["E01", "CD1", 290, "Concluir", "Fantasma"], ["E01", "MT1", 290, "Concluir", "Fantasma"],
    ["E01", "P04", "MP", "Concluir", "Item"], ["E01", "E01", 290, "Concluir", "Fantasma"], ["E01", "CD3", 500, "Concluir", "Item"],
    ["E01", "S01", 300, "", "Item"],
    ["CD3", "A01", 960, "", "Item"], ["CD3", "CD1", 290, "Concluir", "Fantasma"], ["CD3", "MT1", 290, "Concluir", "Fantasma"],
    ["CD3", "P04", "MP", "Concluir", "Item"]
  ],
  opMP: [["Chapa", 10], ["Perfil / barra / cantoneira", 12], ["Peça plástica", 14], ["Peça sob medida", 15]],

  // Códigos já existentes no AX (para RF13 / RN20 / RF19 / RF11)
  axCodigos: {
    "72054701|001": { codigo: "T0211553", descricao: "FUNIL – 72054701" }
  },
  axBloqueados: ["0009876"],
  axChapasGrossas: [
    { codigo: "0061230", descricao: "CHAPA ACO ASTM A36 #31,75MM" },
    { codigo: "0061231", descricao: "CHAPA ACO ASTM A36 #38,10MM" }
  ],
  axSubstitutos: [
    { codigo: "0010450", descricao: "PORCA SEXTAVADA M12 ZINCADA" },
    { codigo: "0010451", descricao: "PORCA SEXTAVADA M12 INOX" }
  ],
  axETC: ["ETC-0451 – FIXADORES ZINCADOS", "ETC-0512 – VEDAÇÕES BORRACHA", "ETC-0603 – PINTURA ESPECIAL"],
  axMaoDeObra: [
    { codigo: "MO-0010", descricao: "MÃO DE OBRA SOLDAGEM" },
    { codigo: "MO-0020", descricao: "MÃO DE OBRA MONTAGEM MECÂNICA" },
    { codigo: "MO-0030", descricao: "MÃO DE OBRA PINTURA" }
  ],

  // Estrutura lida do Inventor: desenho 72054701 – Vazador 1 parte curva (simulação)
  estrutura: [
    { id: "r", pai: null, nivel: 0, emb: "G", desenho: "72054701", posicao: "000", descOrig: "VAZADOR 1 PARTE CURVA", tipo: "conjunto", unidade: "UN", qtd: 1 },
    { id: "1", pai: "r", nivel: 1, emb: "G", desenho: "72054701", posicao: "001", descOrig: "FUNIL", tipo: "conjunto", unidade: "UN", qtd: 1 },
    { id: "1.1", pai: "1", nivel: 2, emb: "", desenho: "72054701", posicao: "1.1", descOrig: "CHAPA ACO ASTM A36 #6,35MM", mp: "0055020", tipo: "chapa", categoria: "ACO CARB ESTRUTURAIS", unidade: "m²", largura: 1200, comprimento: 800, qtd: 1 },
    { id: "1.2", pai: "1", nivel: 2, emb: "", desenho: "72054701", posicao: "1.2", descOrig: "CHAPA ACO ASTM A36 #31,75MM", mp: "", tipo: "chapa", categoria: "ACO CARB ESTRUTURAIS", unidade: "m²", largura: 300, comprimento: 300, qtd: 2 },
    { id: "1.3", pai: "1", nivel: 2, emb: "-", desenho: "72054701", posicao: "1.3", descOrig: "REFORÇO DO FUNIL", mp: "T0211553", tipo: "vinculado", unidade: "UN", qtd: 1 },
    { id: "2", pai: "r", nivel: 1, emb: "G", desenho: "72054701", posicao: "002", descOrig: "GOLA", tipo: "conjunto", unidade: "UN", qtd: 1 },
    { id: "2.1", pai: "2", nivel: 2, emb: "", desenho: "72054701", posicao: "2.1", descOrig: "CHAPA ACO ASTM A36 #4,75MM", mp: "0055018", tipo: "chapa", categoria: "ACO CARB ESTRUTURAIS", unidade: "m²", largura: 500, comprimento: 1500, qtd: 1 },
    { id: "2.2", pai: "2", nivel: 2, emb: "", desenho: "72054701", posicao: "2.2", descOrig: "BARRA REDONDA LAMINADA SAE 1020 Ø4\"", mp: "0047710", tipo: "barra", categoria: "REDONDAS LAMINADAS", diametro: 4, unidade: "mm", comprimento: 650, qtd: 2 },
    { id: "2.3", pai: "2", nivel: 2, emb: "", desenho: "72054701", posicao: "2.3", descOrig: "BARRA REDONDA TREFILADA SAE 1045 Ø1.1/2\"", mp: "0047502", tipo: "barra", categoria: "REDONDAS TREFILADAS ACO CARB", diametro: 1.5, unidade: "mm", comprimento: 1200, qtd: 1 },
    { id: "3", pai: "r", nivel: 1, emb: "PI", desenho: "72054701", posicao: "003", descOrig: "TAMPA USINAGEM", tipo: "peca", unidade: "UN", qtd: 1 },
    { id: "3.1", pai: "3", nivel: 2, emb: "", desenho: "72054701", posicao: "3.1", descOrig: "CANTONEIRA ABAS IGUAIS 2\" x 3/16\"", mp: "0046067", tipo: "perfil", categoria: "CANTONEIRAS", unidade: "mm", comprimento: null, qtd: 4 },
    { id: "4", pai: "r", nivel: 1, emb: "IC", desenho: "72054701", posicao: "004", descOrig: "PARAFUSO SEXT M12 x 40", mp: "0010210", tipo: "comercial", unidade: "UN", qtd: 16 },
    { id: "5", pai: "r", nivel: 1, emb: "IC", desenho: "72054701", posicao: "005", descOrig: "PORCA SEXTAVADA M12", mp: "0009876", tipo: "comercial", unidade: "UN", qtd: 16 },
    { id: "6", pai: "r", nivel: 1, emb: "IC", desenho: "72054701", posicao: "006", descOrig: "ARRUELA LISA M12", mp: "0010330", tipo: "comercial", unidade: "UN", qtd: 32 },
    { id: "7", pai: "r", nivel: 1, emb: "IC", desenho: "72054701", posicao: "007", descOrig: "PINO TRAVA Ø20 x 120", mp: "0010415", tipo: "comercial", unidade: "UN", qtd: 2 }
  ]
};

// Catálogo de requisitos (resumo da especificação funcional – tarefa 32430)
window.IAC_REQS = [
  { id: "RF01", tipo: "RF", titulo: "Seleção da lista, depósito e modelo de item", resumo: "Usuário seleciona lista geradora, depósito, modelo, grupo e tipo de linha. Telas de parametrização com dados vindos do AX; IAC só habilita/desabilita exibição. Botão Atualizar traz novos registros como não habilitados. Cria apenas itens do grupo 03.", tags: ["parametrização", "AX"], bom: false },
  { id: "RF02", tipo: "RF", titulo: "Composição da descrição do item", resumo: "Descrição = descrição original + número do desenho. Ex.: FUNIL VAZADOR – 720799806. Evita descrições duplicadas no AX.", tags: ["cadastro"], bom: false },
  { id: "RF03", tipo: "RF", titulo: "Inclusão de níveis na estrutura", resumo: "Inclusão manual de níveis (processos internos, terceirizados, mão de obra, subestruturas).", tags: ["estrutura"], bom: true },
  { id: "RF04", tipo: "RF", titulo: "Inclusão de mão de obra", resumo: "Liberação dos itens da lista S01 (depósito) para inclusão na estrutura.", tags: ["estrutura"], bom: true },
  { id: "RF05", tipo: "RF", titulo: "Alerta para possível terceirização", resumo: "Linha em amarelo para barra, tubo, perfil ou desenho com \"Usinagem\", \"Usin\" ou \"Usi\". Exportação permitida após validação.", tags: ["validação", "amarelo"], bom: false },
  { id: "RF06", tipo: "RF", titulo: "Reconhecimento de múltiplas folhas", resumo: "Reconhecer desenhos com 2 ou mais folhas de detalhamento (ex.: 71810341 folhas 1/2 e 2/2).", tags: ["leitura"], bom: false },
  { id: "RF07", tipo: "RF", titulo: "Detalhamento único e posição", resumo: "Detalhamento único → posição 001. Detalhado no conjunto → desenho do conjunto e posição da legenda.", tags: ["posição"], bom: false },
  { id: "RF08", tipo: "RF", titulo: "Edição manual de informações", resumo: "Editar desenho, posição e código da matéria-prima.", tags: ["edição"], bom: true },
  { id: "RF09", tipo: "RF", titulo: "Sinalização de erros estruturais", resumo: "Mensagens claras e campos obrigatórios por condição (depósito, operação, quantidade > 0, desenho, posição, medidas por unidade, embarque). Campo faltante = linha vermelha.", tags: ["validação", "vermelho"], bom: false },
  { id: "RF10", tipo: "RF", titulo: "Validação de recircularidade", resumo: "Item não pode estar em sua própria estrutura, direta ou indiretamente (A → B → A). Bloqueia exportação.", tags: ["validação", "vermelho"], bom: false },
  { id: "RF11", tipo: "RF", titulo: "Alteração de código bloqueado", resumo: "Permitir substituição de códigos bloqueados; exportação impedida enquanto existirem.", tags: ["validação", "vermelho"], bom: true },
  { id: "RF12", tipo: "RF", titulo: "Aplicação automática de sucata", resumo: "Sucata variável pelo % da categoria de compras, apenas nas operações habilitadas (Op. 12). Redondos ≥ diâmetro limite (3\") não recebem sucata.", tags: ["sucata", "parametrização"], bom: false },
  { id: "RF13", tipo: "RF", titulo: "Geração automática de códigos", resumo: "Antes de gerar código (G, PI, #, - ou IC), verificar se existe código para o mesmo desenho e posição; permitir reutilizar. Senão gerar código 03.", tags: ["códigos"], bom: false },
  { id: "RF14", tipo: "RF", titulo: "Vínculo automático de ETC", resumo: "ETCs buscadas no AX (TMSA/Gerenciamento de estoque e de depósito/Comum/ETC). Campo ETC preenchido → linha vira IC.", tags: ["ETC"], bom: false },
  { id: "RF15", tipo: "RF", titulo: "Importação parcial por ETC", resumo: "Selecionar itens a importar quando há ETCs fora do escopo, respeitando multiplicidade.", tags: ["ETC", "escopo"], bom: true },
  { id: "RF16", tipo: "RF", titulo: "Flag de triangulação", resumo: "Flag para uso nas regras de cadastro e exportação.", tags: ["cadastro"], bom: false },
  { id: "RF17", tipo: "RF", titulo: "Exibição de motivo dos erros", resumo: "Itens com erro mostram o motivo da inconsistência.", tags: ["validação"], bom: false },
  { id: "RF18", tipo: "RF", titulo: "Reconhecimento do desenho pai", resumo: "Componente detalhado em outra folha/desenho usa o desenho pai na estrutura.", tags: ["leitura", "posição"], bom: false },
  { id: "RF19", tipo: "RF", titulo: "Validação de espessura de chapas", resumo: "Chapa > 25 mm (pela descrição): verificar item compatível no AX, permitir selecionar ou criar novo.", tags: ["validação", "chapas"], bom: false },
  { id: "RF20", tipo: "RF", titulo: "Vinculação manual de códigos existentes", resumo: "Pesquisa por código/descrição, substituição do código gerado, validação de depósito/modelo.", tags: ["códigos"], bom: true },
  { id: "RN01", tipo: "RN", titulo: "Geração obrigatória de código", resumo: "Código 03 obrigatório para G, PI e #; para (-) o usuário decide; IC só quando em mm ou m² (senão usa código do AX).", tags: ["códigos"] },
  { id: "RN02", tipo: "RN", titulo: "Número do item, desenho e posição", resumo: "Obrigatórios em toda linha. MP de peça única: desenho \"--\" / pos 001. Depósito do pai define nº de operação, Concluir e tipo de linha dos filhos (matriz).", tags: ["posição", "parametrização"] },
  { id: "RN03", tipo: "RN", titulo: "Detalhamento único", resumo: "Posição 001 somente para detalhamento único; detalhado no conjunto usa posição da legenda.", tags: ["posição"] },
  { id: "RN04", tipo: "RN", titulo: "Utilização do desenho pai", resumo: "Componente em folha separada usa sempre o desenho pai, mantendo a posição.", tags: ["posição"] },
  { id: "RN05", tipo: "RN", titulo: "Recircularidade", resumo: "Proibido item apontando para si próprio ou relações circulares.", tags: ["validação"] },
  { id: "RN06", tipo: "RN", titulo: "Aplicação de sucata", resumo: "Diâmetro < limite → % da categoria; ≥ limite → sem sucata. Diâmetro lido da descrição.", tags: ["sucata"] },
  { id: "RN07", tipo: "RN", titulo: "Processo de manufatura", resumo: "Terceirizados com manufatura geram dois códigos T00xx.", tags: ["códigos"] },
  { id: "RN08", tipo: "RN", titulo: "Estruturas blank", resumo: "Terceirizados sem manufatura geram apenas um código Txxxx.", tags: ["códigos"] },
  { id: "RN09", tipo: "RN", titulo: "Itens bloqueados", resumo: "Estruturas com códigos bloqueados não são exportadas até regularização.", tags: ["validação"] },
  { id: "RN10", tipo: "RN", titulo: "Itens em vermelho", resumo: "Inconsistência impeditiva. Somente vermelho bloqueia a exportação.", tags: ["vermelho"] },
  { id: "RN11", tipo: "RN", titulo: "Itens em amarelo", resumo: "Alerta; exporta mediante validação do usuário.", tags: ["amarelo"] },
  { id: "RN12", tipo: "RN", titulo: "Reconhecimento de múltiplas folhas", resumo: "Processar todas as folhas do desenho.", tags: ["leitura"] },
  { id: "RN13", tipo: "RN", titulo: "Vínculo de ETC", resumo: "ETCs informadas vinculadas automaticamente na exportação.", tags: ["ETC"] },
  { id: "RN14", tipo: "RN", titulo: "Itens fora de escopo", resumo: "Itens fora de escopo não são importados (mandatório), respeitando multiplicidade.", tags: ["escopo"] },
  { id: "RN15", tipo: "RN", titulo: "Terceirização", resumo: "Barras, tubos, perfis ou usinagem destacados em amarelo.", tags: ["amarelo"] },
  { id: "RN16", tipo: "RN", titulo: "Depósitos e modelos", resumo: "Obtidos do AX e exibidos conforme habilitação do RF01.", tags: ["parametrização"] },
  { id: "RN17", tipo: "RN", titulo: "Restrição de chapas", resumo: "Chapa > 25 mm exporta só após selecionar item existente ou criar novo.", tags: ["chapas"] },
  { id: "RN18", tipo: "RN", titulo: "Estruturas com múltiplas folhas", resumo: "Consolidar folhas em uma única estrutura lógica.", tags: ["leitura"] },
  { id: "RN19", tipo: "RN", titulo: "Desenho e posição da MP", resumo: "Unificada na RN02.", tags: ["posição"] },
  { id: "RN20", tipo: "RN", titulo: "Verificação de código T", resumo: "Antes de criar código T, verificar se o desenho já possui; apresentar e permitir reutilização.", tags: ["códigos"] },
  { id: "RN21", tipo: "RN", titulo: "Alterações só em item novo / nova versão de BOM", resumo: "Versão existente é somente leitura. Nova versão pergunta \"Copiar BOM anterior?\" em cascata para itens 03.", tags: ["BOM"] }
];
