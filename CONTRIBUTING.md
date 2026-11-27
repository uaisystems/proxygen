# Contribuindo com o ProxyGen

Obrigado por considerar uma contribuição. Mudanças pequenas e bem explicadas são mais fáceis de revisar e manter.

## Preparação

Requisitos:

- Windows 10 ou 11;
- .NET SDK 10;
- Git.

```powershell
git clone https://github.com/uaisystems/proxygen.git
cd proxygen
dotnet restore
dotnet build .\ProxyGen\ProxyGen.csproj
dotnet run --project .\tests\ProxyGen.ProtocolTest\ProxyGen.ProtocolTest.csproj
```

## Fluxo recomendado

1. Crie uma issue descrevendo bugs ou alterações relevantes.
2. Crie uma branch a partir de `main`.
3. Mantenha cada pull request focado em um único objetivo.
4. Inclua testes para alterações no protocolo ou na autenticação.
5. Confirme que o build termina sem avisos.

## Convenções

- Código e identificadores em inglês; interface e documentação do usuário em português.
- Não registre senhas, tokens, IPs residenciais ou outros dados pessoais.
- Não reduza os controles de autenticação ou exposição de rede sem uma discussão prévia.
- Use mensagens de commit objetivas, preferencialmente no padrão Conventional Commits.

Ao contribuir, você concorda que sua contribuição será distribuída sob a licença MIT do projeto.
