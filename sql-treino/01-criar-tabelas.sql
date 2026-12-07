--CREATE DATABASE MesTreino;
--GO
--USE MesTreino;	
--GO

--CREATE TABLE Maquinas (
--	MaquinaId INT IDENTITY(1,1) PRIMARY KEY,	
--	Codigo NVARCHAR(20) NOT NULL UNIQUE,
--	Descricao NVARCHAR(100) NOT NULL,
--	Seccao NVARCHAR(30) NOT NULL,
--	VelocidadeNominal INT NOT NULL,
--	Ativa BIT NOT NULL DEFAULT 1
--	);

--CREATE TABLE Artigos (
--	ArtigoId INT IDENTITY(1,1) PRIMARY KEY,
--	Codigo NVARCHAR(30) NOT NULL UNIQUE,
--	Descricao NVARCHAR(100) NOT NULL,
--	Tipo NVARCHAR(20) NOT NULL,
--		CHECK (Tipo IN('MATERIA_PRIMA', 'PRODUTO_ACABADO')), --só vai aceitar estes dois valores
--	Unidade NVARCHAR(5) NOT NULL
--	);
		
--INSERT INTO Artigos (Codigo, Descricao, Tipo, Unidade)
--VALUES (N'CU-ROD-8', N'Vergalhão de cobre 8mm', N'MATERIA_PRIMA', N'kg');

--INSERT INTO Artigos (Codigo, Descricao, Tipo, Unidade)
--VALUES (N'CU-ROD-9', N'Vergalhão de cobre 8mm', N'PRODUTO_ACABADO', N'kg');


/* =====================================================================
   TABELA ORDENSPRODUCAO  (a primeira com CHAVE ESTRANGEIRA)
   =====================================================================
   Uma ordem de produção diz: "produz X metros do artigo Y entre a
   data A e a data B". O "artigo Y" não é escrito como texto: guardamos
   só o ArtigoId, que aponta para a tabela Artigos.

       Artigos                     OrdensProducao
       --------                    --------------
       ArtigoId (PK)  <──────────  ArtigoId (FK)
       Codigo                      NumeroOrdem
       ...                         ...

   A CHAVE ESTRANGEIRA (FOREIGN KEY) garante que só se podem criar
   ordens de artigos que EXISTEM na tabela Artigos.

   COMO EXECUTAR: seleciona do "CREATE TABLE" até ao ");" e carrega em
   Ctrl+Shift+E. Depois faz o mesmo com cada INSERT de teste, um a um.
   ===================================================================== */

CREATE TABLE OrdensProducao (
	-- Número da ordem gerado automaticamente (1, 2, 3...) e chave primária
	OrdemId INT IDENTITY(1,1) PRIMARY KEY,

	-- Número "de negócio" da ordem, o que as pessoas usam (ex.: 'SFC001234').
	-- UNIQUE: não pode haver duas ordens com o mesmo número.
	NumeroOrdem NVARCHAR(20) NOT NULL UNIQUE,

	-- Que artigo vamos produzir. É só um número: o ID de uma linha da
	-- tabela Artigos. A ligação é feita pela regra FK_Ordens_Artigos (em baixo).
	ArtigoId INT NOT NULL,

	-- Quantidade a produzir. DECIMAL(12,2) = até 12 dígitos no total,
	-- 2 deles depois da vírgula (ex.: 5000.00). Bom para quantidades.
	QtdPlaneada DECIMAL(12,2) NOT NULL,

	-- Estado da ordem: só aceita estes 4 valores (como fizeste no Tipo dos Artigos).
	Estado NVARCHAR(20) NOT NULL
		CHECK (Estado IN ('PLANEADA', 'EM_CURSO', 'CONCLUIDA', 'CANCELADA')),

	-- DATE = só a data, sem horas. Escreve-se 'AAAA-MM-DD'.
	DataInicioPlaneada DATE NOT NULL,
	DataFimPlaneada DATE NOT NULL,


	CONSTRAINT FK_Ordens_Artigos
		FOREIGN KEY (ArtigoId) REFERENCES Artigos(ArtigoId)
);


/* ---------------------------------------------------------------------
   TESTE 1 - Deve FUNCIONAR
   ---------------------------------------------------------------------
   O ArtigoId 4 existe na tua tabela Artigos (é o 'CU-ROD-9', que
   gravaste como PRODUTO_ACABADO). Resultado esperado:
   "(1 linha(s) afetada(s))".
   Nota: não escrevemos o OrdemId - o IDENTITY gera-o sozinho.        */
INSERT INTO OrdensProducao (NumeroOrdem, ArtigoId, QtdPlaneada, Estado, DataInicioPlaneada, DataFimPlaneada)
VALUES (N'SFC001234', 4, 5000, N'PLANEADA', '2026-12-08', '2026-12-10');


/* ---------------------------------------------------------------------
   TESTE 2 - Deve FALHAR (de propósito!)
   ---------------------------------------------------------------------
   Não existe nenhum artigo com ArtigoId = 999. A chave estrangeira
   bloqueia o INSERT. Erro esperado (parecido com):
     "The INSERT statement conflicted with the FOREIGN KEY constraint
      "FK_Ordens_Artigos"..."
   Repara que o nome da regra aparece no erro!                        */
INSERT INTO OrdensProducao (NumeroOrdem, ArtigoId, QtdPlaneada, Estado, DataInicioPlaneada, DataFimPlaneada)
VALUES (N'SFC001235', 999, 3000, N'PLANEADA', '2026-12-09', '2026-12-11');


/*
   Juntamos as duas tabelas pela chave estrangeira, para mostrar o
   CÓDIGO do artigo em vez do número (que não diz nada a ninguém).
   "o" e "a" são alcunhas (aliases) das tabelas, para escrever menos.
   Esperado: 1 linha, a SFC001234 com o artigo CU-ROD-9.              */

SELECT o.NumeroOrdem, a.Codigo AS Artigo, o.QtdPlaneada, o.Estado, o.DataFimPlaneada
FROM OrdensProducao o
JOIN Artigos a ON a.ArtigoId = o.ArtigoId;

SELECT * FROM OrdensProducao;