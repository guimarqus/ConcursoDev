# ConcursoDev

Monitor pessoal de concursos de TI em Porto Velho e Rondônia, incluindo concursos federais com lotação no estado. Um projeto ASP.NET Core com EF Core, SQLite e interface em HTML, CSS e JavaScript.

## Executar

Instale um SDK .NET 10 ou mais recente com runtime ASP.NET Core 10. Na raiz do repositório:

~~~shell
dotnet run
~~~

Abra [http://localhost:5137](http://localhost:5137). A aplicação cria o arquivo local `concursos.db` na primeira execução. Para guardar uma cópia do banco, encerre a aplicação antes de copiar o arquivo.

Se a porta 5137 estiver ocupada, use `dotnet run -- --PortaLocal=5138` e abra a porta informada. A escuta continua limitada a localhost.

## Usar

- **Dashboard** mostra os indicadores, a última execução, as oportunidades filtráveis e o histórico. **Atualizar concursos** consulta as fontes imediatamente.
- Use **Novo concurso** para cadastrar um certame e cargo. No detalhe, use **Editar** para corrigir os dados e **Favoritar** para acompanhá-lo.
- A listagem destaca remuneração, vagas e período de inscrição. No detalhe ficam os requisitos do cargo, o resumo, o conteúdo programático e os links oficiais e de estudo. Os links externos abrem em outra aba. Qconcursos e Estratégia abrem a página principal se faltar um link específico.
- Em **Importar edital**, selecione um PDF ou informe seu endereço oficial. Envie o formulário vazio para usar a cópia importada ou buscar o link cadastrado. Para verificar uma alteração no PDF de origem, informe a URL novamente. O limite é de 25 MiB e 300 páginas, com texto selecionável. A análise usa o texto extraído com marcadores de página. Um PDF com o mesmo conteúdo e para o mesmo concurso reutiliza a análise salva.
- Os campos sem dados aparecem como **Não informado**. A lista sinaliza quando o concurso ainda não teve verificação por uma fonte ou quando a última verificação tem mais de três dias.

## Fontes e agenda

A integração direta consulta o [portal de concursos técnico-administrativos do IFRO](https://selecao.ifro.edu.br/tecnico-administrativo), examina editais disponíveis e registra cargos de TI reconhecidos no texto. O conector interpreta atos publicados no portal para indicar a situação. Os dados importados podem ser completados no detalhe.

A pesquisa assistida usa a ferramenta [web_search da Responses API](https://developers.openai.com/api/docs/guides/tools-web-search) para procurar certames e atos recentes da SETIC, SEFIN, SEPOG, SEMEC, SEDAM, IPAM, Prefeitura de Porto Velho, TJRO, TCE-RO, MPRO, ALE-RO, DETRAN-RO, IFRO, UNIR, TRT-14 e TRE-RO, além de seleções nacionais com lotação confirmada em Rondônia. A busca inclui até 12 registros já monitorados, priorizando favoritos e os que aguardam verificação há mais tempo. O [TRT-14](https://portal.trt14.jus.br/portal/concursos) e o [TRE-RO](https://www.tre-ro.jus.br/institucional/concurso-publico/concurso-publico) têm páginas oficiais usadas como pontos de partida.

A aplicação valida o JSON da resposta, exige uma busca concluída e cruza os links com as fontes que a ferramenta devolveu. Cada resultado precisa de página oficial do certame e de uma referência oficial para a situação. Os links opcionais sem fonte são descartados. Na atualização, o SQLite preserva os concursos e os favoritos existentes e associa as novas informações pelo identificador da fonte, pelo órgão, certame e cargo ou pelo link específico. O histórico mostra a quantidade aceita, as falhas e os descartes.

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

O padrão é `gpt-4.1-mini`. Para alterar, defina `OpenAI__Model` com um modelo compatível com Structured Outputs e pesquisa web na Responses API. Para usar a IA só na análise de PDFs, defina `$env:OpenAI__PesquisaWeb = 'false'` antes de iniciar. Cada atualização faz uma solicitação de pesquisa assistida com até dez chamadas da ferramenta e 6.500 tokens de saída. Cada PDF novo analisado envia o cargo e o texto extraído, com limite de 2.600 tokens de saída. As chamadas à API podem gerar cobrança.

## Verificação local

~~~shell
dotnet build
~~~

1. Inicie com `dotnet run` e abra o dashboard. Clique em **Atualizar concursos**. Verifique o resultado no histórico e abra um concurso do IFRO para conferir a fonte, o edital oficial e os links de estudo.
2. Com uma chave configurada e a pesquisa habilitada, execute **Atualizar concursos**. No histórico, procure **OpenAI (web_search)**. Zero resultados com fontes é um resultado possível. Uma falha de API aparece no histórico com o código HTTP (por exemplo, 401 para credenciais ou 429 para limite ou cota).
3. Execute outra atualização e confira a contagem, os links das fontes e se os mesmos concursos foram reaproveitados. A segunda busca pode encontrar outras oportunidades legítimas.
4. No detalhe, envie um edital oficial em PDF e confira o resumo, o conteúdo programático e as páginas citadas. Envie o mesmo arquivo novamente para verificar a reutilização. Para confirmar a recuperação do agendamento, inicie a aplicação após as 11h37 em um dia em que ela ainda não registrou atualização agendada e consulte o histórico.
