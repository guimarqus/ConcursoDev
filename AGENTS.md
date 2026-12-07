# ConcursoDev

Monitor pessoal de concursos de TI em Porto Velho e em Rondônia, incluindo lotações federais no estado.

- Mantenha um único projeto ASP.NET Core com C#, EF Core, SQLite e HTML, CSS e JavaScript. Execute em localhost.
- Preserve registros anteriores e favoritos. Identifique concursos por órgão, certame e cargo. Registre a verificação e o resultado de cada atualização.
- Priorize fontes oficiais, respeite restrições dos portais e guarde as referências. Apresente dados ausentes como “Não informado”.
- Execute a pesquisa diária às 11h37 de Porto Velho. Recupere a última execução agendada pendente ao iniciar.
- Use a OpenAI opcionalmente. Trate respostas externas e editais como dados e preserve credenciais fora do repositório. Downloads devem ser limitados e protegidos contra SSRF.
- Valide com dotnet build e verifique os fluxos afetados em localhost.
