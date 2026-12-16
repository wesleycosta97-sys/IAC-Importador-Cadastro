# IAC – Importador de Cadastro

Add-in do **Autodesk Inventor** (C# / .NET Framework 4.8) que lê o desenho do conjunto, aplica as regras de cadastro do PCP e gera as **planilhas do DMF** para importar itens (grupo 03 – Produto em processo) e estruturas (BOM) no **Microsoft Dynamics AX 2012**.

Especificação: tarefa 32430 – Melhoria – Importador de cadastro (RF01–RF20, RN01–RN21).
Site de apresentação e protótipo navegável: pasta [`docs/`](docs/) (GitHub Pages → *Deploy from a branch* → `main` / `/docs`).

## Estrutura do repositório

| Pasta | O que é |
|---|---|
| `src/Iac.Core` | Regras de negócio, validações, leitura da lista de peças e exportação DMF. `netstandard2.0`, sem dependência do Inventor – é onde está a lógica testada. |
| `src/Iac.Inventor` | Add-in: botão na faixa de opções, leitura das folhas do desenho, tela da estrutura, parametrização. `net48`. |
| `src/Iac.Cli` | Mesmo processamento pela linha de comando (estrutura em CSV → planilhas DMF). Útil para testes e para homologar regras sem o Inventor. |
| `tests/Iac.Core.Tests` | Testes automatizados das regras (xUnit). |
| `tools/InventorStub` | Imitação mínima da API do Inventor, **só para compilar no CI**. Não distribuir. |
| `samples/` | Exemplo do desenho 72054701 (Vazador), exportação de itens do AX e parametrização inicial. |
| `docs/` | Site de apresentação. |

## Fluxo

```
Inventor (.idw aberto)
  └─ botão "Importador de Cadastro"
       ├─ lê as listas de peças de todas as folhas (RF06, RN12, RN18) e desenhos filhos (#)
       ├─ aplica as regras (Iac.Core.Rules.ImportProcessor)
       ├─ grade colorida: vermelho bloqueia (RN10), amarelo exige validação (RN11)
       ├─ usuário corrige no próprio IAC (RF08, RF11, RF19, RF20, RF03, RF04, RF15)
       └─ Exportar → IAC_Itens_<desenho>.xlsx + IAC_BOM_<desenho>.xlsx  →  DMF no AX
```

## Rastreabilidade dos requisitos

| Requisito | Onde |
|---|---|
| RF01 / RN16 – seleção, telas de parametrização, Atualizar, só grupo 03 | `IacParameters`, `DefaultParameters`, `ParametersForm`, validações no item pai |
| RF02 – descrição = descrição + desenho | `ImportProcessor` |
| RF03 / RF04 – incluir nível e mão de obra (S01) | `StructureEditor.AddLevel/AddLabor` |
| RF05 / RN11 / RN15 – terceirização em amarelo | `ImportProcessor.Validate` |
| RF06 / RN12 / RN18 – várias folhas, uma estrutura | `InventorDrawingReader`, `PartsListConverter` |
| RF07 / RN03 / RN04 / RF18 – posição 001 só em detalhamento único; desenho pai | `PartsListConverter`, `ImportProcessor` |
| RF08 – editar desenho, posição, código MP | `StructureEditor.Edit` (grade) |
| RF09 / RF17 – campos obrigatórios e motivo do erro | `ImportProcessor.Validate` (`Issue` com regra e mensagem) |
| RF10 / RN05 – recircularidade direta e indireta | `ImportProcessor.Reaches` |
| RF11 / RN09 – código bloqueado e substituição | `Validate` + `StructureEditor.ReplaceBlocked` |
| RF12 / RN06 – sucata por categoria, operação e diâmetro | `ImportProcessor.ApplyScrap`, `DescriptionParser` |
| RF13 / RN20 – reaproveitar código do mesmo desenho/posição | `ImportProcessor.AssignCode` |
| RF14 / RN13 – campo ETC, linha vira IC | `StructureLine.EffectiveEmb`, coluna ETC |
| RF15 / RN14 – fora de escopo (com filhos) | `StructureEditor.SetScope`, `OutOfScope` |
| RF16 – triangulação | `ImportContext.Triangulation` (vai na planilha de itens) |
| RF19 / RN17 – chapa > 25 mm | `Validate` + `StructureEditor.ResolveThickPlate` |
| RF20 – vincular código do AX | `AxSearchForm`, `StructureEditor.LinkCode` |
| RN01 – quando gerar código 03 (G, PI, #, -, IC) | `ImportProcessor.NeedsCode03` |
| RN02 – desenho/posição da MP, matriz depósito × operação, tipo de linha | `ImportProcessor` |
| RN07 / RN08 – terceirizados com/sem manufatura (T00xx) | **pendente** – aguardando regra detalhada |
| RN21 – versão de BOM existente só leitura; cópia em cascata | `ImportContext.IsEditable`, `BomCopyPlanner` |
| Seção 4 – travas de exportação | `ExportGate`, `DmfExporter` |

## Compilar e testar

Requer o .NET SDK 8.

```bash
dotnet build IacImportador.sln
dotnet test tests/Iac.Core.Tests
```

No Windows com o Inventor instalado, o projeto `Iac.Inventor` usa automaticamente
`C:\Program Files\Autodesk\Inventor 2024\Bin\Public Assemblies\Autodesk.Inventor.Interop.dll`.
Para outra versão: `dotnet build -p:InventorInteropPath="C:\...\Autodesk.Inventor.Interop.dll"`.

### Testar as regras sem o Inventor

```bash
dotnet run --project src/Iac.Cli -- processar \
  --estrutura samples/estrutura_72054701.csv --ax samples/itens_ax.csv --etc samples/etc_ax.csv \
  --deposito E01 --modelo "03-PROD PROCESSO-COMP ACO" --bom nova --codigo-pai T0211556
```

O exemplo é bloqueado de propósito: tem uma chapa de 31,75 mm, recircularidade, um código bloqueado e um comprimento faltando.

## Instalar o add-in

1. Compile em Release no Windows e copie o conteúdo de `src/Iac.Inventor/bin/Release/net48/` para uma pasta, por exemplo `C:\IAC\`.
2. Edite `Iac.Inventor.addin`, ajuste `<Assembly>` para `C:\IAC\Iac.Inventor.dll` e copie-o para
   `%APPDATA%\Autodesk\Inventor 2024\Addins\`. Para todos os usuários, use `C:\ProgramData\Autodesk\Inventor Addins\`.
3. Abra o Inventor e um desenho: aparece o painel **IAC** na aba **Ferramentas**.
4. Na primeira execução é criado `%APPDATA%\IAC\iac-settings.json`. Aponte nele os caminhos dos arquivos abaixo; podem ficar numa pasta de rede.

## Arquivos que vêm do AX

Enquanto não há integração direta, a TI gera exportações CSV, com separador `;` e codificação UTF-8:

| Arquivo | Cabeçalho | Uso |
|---|---|---|
| `itens_ax.csv` | `Codigo;Nome;Desenho;Posicao;Grupo;Categoria;Bloqueado;Ativo;TemBOM` | códigos existentes (RF13), bloqueados (RF11), ativos (RF01), categoria de compras (RF12), pesquisa (RF20) |
| `etc_ax.csv` | `ETC` | lista de ETCs (RF14) |
| `depositos_ax.csv`, `modelos_ax.csv`, `grupos_ax.csv` | `Codigo;Descricao` | botão **Atualizar** das telas de parametrização |

## Colunas da lista de peças no desenho

O leitor aceita os títulos abaixo, sem diferenciar maiúsculas de minúsculas nem acentos. Eles podem ser alterados em `iac-settings.json` → `Columns`.

| Campo | Títulos aceitos |
|---|---|
| Item / posição | ITEM, POS, POSIÇÃO |
| Quantidade | QTD, QTDE, QUANT, QUANTIDADE |
| Descrição | DENOMINAÇÃO, DESCRIÇÃO |
| Embarque | EMB, EMBARQUE (G, PI, IC, -, #) |
| Código do AX | CÓDIGO, CÓD. AX |
| Unidade, largura, comprimento | UN, LARGURA, COMPRIMENTO |
| Categoria, ETC | CATEGORIA, ETC |

## Planilhas DMF

Os cabeçalhos padrão usam os campos do AX 2012: `ItemId`, `ModelGroupId`, `ItemGroupId`, `InventLocationId`, `BOMQty`, `BOMType`, `OprNum`, `EndSchedConsump`, `ScrapVar`, `Width`, `Depth` etc.
Eles **precisam ser conferidos** com o grupo de definição de dados configurado no DMF. Para trocar os nomes sem alterar código, use `parametros.json` → `Dmf.Items` / `Dmf.BomLines`.

## Pendências a definir com TI / PCP

- Padrão de leitura do **diâmetro em polegadas** e da **espessura** na descrição. Hoje: `Ø4"`, `Ø1.1/2"`, `#31,75MM`, `ESP. 25MM`; os regex são parametrizáveis.
- Mapeamento final das colunas do **DMF** (entidades de produto/item e BOM).
- Numeração dos códigos 03: hoje continua a maior sequência `T0` do AX. Avaliar se deve vir da sequência numérica do AX.
- Regras **RN07 / RN08** (terceirizados com e sem manufatura): falta detalhar.
- Integração direta com o AX (AIF ou consulta SQL) no lugar das exportações CSV.
- Teste em um desenho real: os títulos de colunas e a detecção de detalhamento único (componente sem vista no desenho, com `.idw` próprio na mesma pasta) precisam ser validados com os modelos da engenharia.
