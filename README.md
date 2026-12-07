# Mini-MES

Um **MES (Manufacturing Execution System)** simplificado, feito para aprender como um ERP e um MES trocam informação na indústria.

O projeto simula a integração **ERP → MES**: o ERP (ex.: Infor LN) envia ordens de produção em formato **BOD** (XML), e o Mini-MES recebe-as, valida-as e regista o resultado.

```
 ERP (simulado)                 Mini-MES
┌──────────────┐        ┌──────────────────────┐
│ BOD em XML   │        │ 1. Lê o XML          │──► processados/  (sucesso)
│ na pasta     │───────►│ 2. Extrai os dados   │
│ entrada/     │        │ 3. Valida            │──► erros/        (falha)
└──────────────┘        └──────────────────────┘
```

> ⚠️ Projeto de aprendizagem. Todos os dados (ordens, artigos, BODs) são **fictícios**.

## Funcionalidades (Fase 1)

- **Leitura de BODs**: lê todos os ficheiros `.xml` da pasta `entrada`, no formato `SyncProductionOrder`.
- **Extração dos dados da ordem**: número da ordem, artigo, quantidade e unidade.
- **Validação completa**: ficheiro não vazio, XML bem formado, campos obrigatórios presentes e quantidade numérica e maior que zero.
- **Mensagens de erro claras em português**: cada erro diz exatamente o que está mal (ex.: `Campo obrigatório em falta: ItemID/ID (artigo)`). Se houver vários problemas no mesmo BOD, são todos indicados de uma vez.
- **Encaminhamento dos ficheiros**:
  - `processados/`: BODs tratados com sucesso;
  - `erros/`: BODs com problemas, para análise e reprocessamento.
- **Logs com Serilog**, na consola e num ficheiro por dia (`logs/mini-mes-AAAAMMDD.txt`), com o `BODID` e o número da ordem para facilitar a pesquisa.
- **Resumo final** com o total de BODs processados e rejeitados.
- **Tolerância a erros**: um ficheiro com erro não impede o processamento dos restantes, e os erros inesperados ficam registados com a stack trace completa.

## Exemplo de BOD

```xml
<SyncProductionOrder>
  <ApplicationArea>
    <BODID>abc-123</BODID>
  </ApplicationArea>
  <DataArea>
    <ProductionOrder>
      <ProductionOrderHeader>
        <DocumentID><ID>SFC001234</ID></DocumentID>
        <ItemID><ID>CU-WIRE-0.5MM</ID></ItemID>
        <Quantity unitCode="M">5000</Quantity>
      </ProductionOrderHeader>
    </ProductionOrder>
  </DataArea>
</SyncProductionOrder>
```

Resultado na consola:

```
2026-12-04 16:06:09.912 [INF] BOD abc-123: ordem SFC001234 recebida, 5000 M de CU-WIRE-0.5MM
```

## Ficheiros de teste

A pasta `Mini-MES/entrada` tem 8 BODs para testar os diferentes cenários:

| Ficheiro | Cenário | Mensagem no log |
|---|---|---|
| `ordem1.xml` | BOD válido | ✅ `ordem SFC001234 recebida, 5000 M de CU-WIRE-0.5MM` |
| `ordem2_quantidade_negativa.xml` | Quantidade `-100` | ❌ `Quantidade tem de ser maior que zero (recebido: -100)` |
| `ordem3_quantidade_texto.xml` | Quantidade `abc` | ❌ `Quantidade inválida: 'abc' não é um número` |
| `ordem4_sem_item.xml` | Falta o `<ItemID>` | ❌ `Campo obrigatório em falta: ItemID/ID (artigo)` |
| `ordem5_sem_unidade.xml` | Falta o atributo `unitCode` | ❌ `Campo obrigatório em falta: atributo unitCode de Quantity (unidade)` |
| `ordem6_sem_bodid.xml` | Falta o `<BODID>` | ❌ `Campo obrigatório em falta: BODID` |
| `ordem7_xml_mal_formado.xml` | Tag mal fechada | ❌ `XML mal formado na linha 12, posição 19 (...)` |
| `ordem8_vazio.xml` | Ficheiro vazio | ❌ `Ficheiro vazio` |

## Logs

Os logs são escritos com **Serilog** em dois destinos:

| Destino | Níveis | Onde |
|---|---|---|
| Consola | `INF`, `WRN`, `ERR` | Janela do programa |
| Ficheiro | `DBG`, `INF`, `WRN`, `ERR` | `bin/Debug/net10.0/logs/mini-mes-AAAAMMDD.txt` (um ficheiro por dia) |

Exemplo de um BOD rejeitado:

```
2026-12-04 16:06:09.922 [ERR] ordem4_sem_item.xml rejeitado (BOD abc-004, ordem SFC001237): Campo obrigatório em falta: ItemID/ID (artigo)
```

Os logs são **estruturados**: valores como `BodId` e `NumeroOrdem` são guardados como campos, o que permite, no futuro, enviá-los para uma ferramenta como o Seq e pesquisar por ordem ou por BOD.

## Como correr

**Requisitos:** [.NET 10 SDK](https://dotnet.microsoft.com/download) e, opcionalmente, o Visual Studio 2026.

**No Visual Studio:**
1. Abrir `Mini-MES.slnx`.
2. `Ctrl+F5` para correr sem depuração, ou `F5` para correr com o debugger.

**Na linha de comandos:**
```bash
dotnet build
cd Mini-MES/bin/Debug/net10.0
./Mini-MES.exe
```

Os ficheiros da pasta `entrada` são copiados automaticamente para a pasta de execução em cada build (`CopyToOutputDirectory` no `.csproj`).

## Treino de SQL

A pasta `sql-treino/` tem scripts **T-SQL** para treinar consultas, numa base de dados de uma fábrica fictícia de fio de cobre. É uma base de dados **separada** da aplicação (`MesTreino`) e serve de preparação para a Fase 2.

```
Artigos ──< OrdensProducao ──< Operacoes ──< Confirmacoes
                                   │
                               Maquinas
```

| Ficheiro | Conteúdo | Estado |
|---|---|---|
| `01-criar-tabelas.sql` | Criação da base de dados e das tabelas | Em curso |
| `02-inserir-dados.sql` | Dados fictícios de uma semana de produção | Por fazer |
| `03-consultas.sql` | Consultas: SELECT, JOIN, GROUP BY... | Por fazer |

**Como correr:**
1. No Visual Studio, abrir o script e ligar ao servidor `(localdb)\MSSQLLocalDB` (botão **Conectar** na barra do editor).
2. Selecionar o bloco a executar e carregar em `Ctrl+Shift+E` (sem nada selecionado, corre o ficheiro inteiro).
3. Ver os dados: `SELECT * FROM NomeDaTabela;` ou, no **Pesquisador de Objetos do SQL Server**, botão direito na tabela → **Exibir Dados**.

> ⚠️ Confirmar sempre na barra de baixo que a ligação é ao `(localdb)\MSSQLLocalDB` (base de dados local) antes de executar.

**Progresso:**
- [x] Base de dados `MesTreino`
- [x] Tabela `Maquinas` (PK, `IDENTITY`, `UNIQUE`, `DEFAULT`)
- [x] Tabela `Artigos` (com `CHECK` para o tipo de artigo)
- [x] Tabela `OrdensProducao` (primeira **chave estrangeira**, para `Artigos`)
- [ ] Tabela `Operacoes` (duas chaves estrangeiras: ordem e máquina)
- [ ] Tabela `Confirmacoes`
- [ ] Inserir dados fictícios
- [ ] Exercícios de consulta (SELECT, JOIN, GROUP BY, casos de suporte)

**Conceitos SQL treinados até agora:** `CREATE DATABASE`, `CREATE TABLE`, `INSERT`, `SELECT`, `JOIN`, chave primária (PK), chave estrangeira (FK), `IDENTITY`, `UNIQUE`, `NOT NULL`, `CHECK`, `DEFAULT`, tipos de dados (`INT`, `NVARCHAR`, `DECIMAL`, `DATE`, `BIT`).

## Tecnologias

- **C#** / **.NET 10**
- **LINQ to XML** (`System.Xml.Linq`) para ler os BODs
- **Serilog** para logs na consola e em ficheiro
- **SQL Server LocalDB** / **T-SQL** (treino de SQL)
- **Visual Studio 2026**
- **Git** / **GitHub**

## Próximas fases

- [x] **Fase 1**: leitor de BODs com validação e logs
- [x] Mensagens de erro claras em português
- [x] Logs em ficheiro com **Serilog**
- [ ] Treino de SQL (pasta `sql-treino/`), em curso
- [ ] **Fase 2**: guardar as ordens em **SQL Server** com **Entity Framework Core**
- [ ] **Fase 3**: **API REST** (ASP.NET Core) para os terminais dos operadores
- [ ] **Fase 4**: simulador de máquina (Worker Service) com dados de produção e OEE
- [ ] **Fase 5**: confirmações de produção de volta ao ERP (BOD de saída)

## Conceitos

- **ERP**: sistema de gestão da empresa (planeamento, stock, custos). Ex.: Infor LN, SAP.
- **MES**: sistema que gere a execução da produção no chão de fábrica (ordens, rastreabilidade, qualidade).
- **BOD** (*Business Object Document*): mensagem XML usada pela Infor para trocar dados entre sistemas, baseada na norma OAGIS. Tem um verbo (ex.: `Sync`) e um substantivo (ex.: `ProductionOrder`).
- **ION**: middleware da Infor que encaminha os BODs entre sistemas.
