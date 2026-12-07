# ConcursoDev

Monitor pessoal de concursos de TI em Porto Velho e Rondônia, incluindo concursos federais com lotação no estado. Um projeto ASP.NET Core com EF Core, SQLite e interface em HTML, CSS e JavaScript.

## Executar

Instale um SDK .NET 10 ou mais recente com runtime ASP.NET Core 10. Na raiz do repositório:

~~~shell
dotnet run
~~~

Abra [http://localhost:5137](http://localhost:5137). A aplicação cria o arquivo local `concursos.db` na primeira execução. Para guardar uma cópia do banco, encerre a aplicação antes de copiar o arquivo.

## Usar

- **Dashboard** mostra os indicadores, a última execução, as oportunidades filtráveis e o histórico. **Atualizar concursos** consulta as fontes imediatamente.
- Use **Novo concurso** para cadastrar um certame e cargo. No detalhe, use **Editar** para corrigir os dados e **Favoritar** para acompanhá-lo.
- No detalhe ficam as informações, os links oficiais e de estudo, as fontes e os editais importados. Os links externos abrem em outra aba. Qconcursos e Estratégia abrem a página principal se faltar um link específico.
- Em **Importar edital**, selecione um PDF ou informe o endereço oficial do PDF. Para usar o link salvo ou, se ele estiver vazio, reprocessar o último PDF importado, envie o formulário vazio. O limite é de 25 MiB e 300 páginas, com texto selecionável. O resumo inclui referências às páginas do PDF. Um PDF com o mesmo conteúdo e para o mesmo concurso reutiliza a análise salva.
- Os campos sem dados aparecem como **Não informado**. A lista sinaliza quando o concurso ainda não teve verificação por uma fonte ou quando a última verificação tem mais de três dias.

## Fontes e agenda

A integração direta consulta o [portal de concursos técnico-administrativos do IFRO](https://selecao.ifro.edu.br/tecnico-administrativo), examina editais disponíveis e registra cargos de TI reconhecidos no texto. O conector interpreta atos publicados no portal para indicar a situação. Os dados importados podem ser completados no detalhe.

A pesquisa assistida usa a ferramenta [web_search da Responses API](https://developers.openai.com/api/docs/guides/tools-web-search) para ampliar a cobertura a SETIC, SEFIN, SEMEC, SEPOG, SEDAM, IPAM, Prefeitura de Porto Velho, TJRO, TCE-RO, MPRO, ALE-RO, DETRAN-RO, UNIR e outros órgãos. A busca depende das fontes acessíveis e exige referência oficial encontrada pela ferramenta. O histórico indica falhas e resultados parciais.

A atualização roda diariamente às **11h37 no horário de Porto Velho**. Ao abrir a aplicação depois de perder o horário, o serviço executa o agendamento mais recente ainda pendente. O histórico registra os totais encontrados, adicionados e atualizados. O serviço preserva os registros e favoritos entre atualizações.

## OpenAI

A configuração é opcional. Sem chave, o IFRO, o cadastro manual, os favoritos e a extração de texto dos PDFs continuam disponíveis.

Configure a chave em uma variável da sessão do PowerShell:

~~~powershell
$env:OPENAI_API_KEY = '<sua chave>'
dotnet run
~~~

Ou use .NET User Secrets:

~~~powershell
dotnet user-secrets set "OpenAI:ApiKey" "<sua chave>"
dotnet run
~~~

O padrão é `gpt-4.1-mini`. Configure outro modelo compatível com a Responses API em `OpenAI__Model`. Para usar a IA só na análise de PDFs, configure `OpenAI__PesquisaWeb=false`. As chamadas à API podem gerar cobrança. Na análise, o texto extraído e o cargo são enviados à OpenAI.

## Verificação local

~~~shell
dotnet build
~~~

Com o processo em execução, verifique o dashboard, rode duas atualizações e confira no histórico se a segunda mantém os concursos sem duplicação. Use o detalhe de um concurso para testar favoritos e a importação do PDF oficial. Com uma chave configurada, repita a importação e confira a análise e as referências às páginas.
