<p align="center">
  <img src="ProxyGen/Assets/proxygen-logo.png" width="132" alt="Logo do ProxyGen">
</p>

<h1 align="center">ProxyGen</h1>

<p align="center">
  Transforme seu PC Windows em um proxy SOCKS5 residencial autenticado.<br>
  Simples para iniciar, claro para operar e sem depender de VPS.
</p>

<p align="center">
  <a href="https://github.com/uaisystems/proxygen/actions/workflows/build.yml"><img alt="Build" src="https://github.com/uaisystems/proxygen/actions/workflows/build.yml/badge.svg"></a>
  <a href="LICENSE"><img alt="Licença MIT" src="https://img.shields.io/badge/license-MIT-0A1F44.svg"></a>
  <img alt="Windows 10 e 11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows11&logoColor=white">
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white">
</p>

<p align="center">
  <img src="docs/assets/app-preview.png" alt="Interface do ProxyGen no Windows 11" width="900">
</p>

## O que é

O ProxyGen executa um servidor SOCKS5 diretamente no computador Windows. Aplicações autorizadas conectam-se usando um endereço no formato:

```text
socks5://usuario:senha@IP_PUBLICO:porta
```

As conexões de saída usam a internet e o IP público da residência onde o ProxyGen está rodando.

## Destaques

- autenticação SOCKS5 por usuário e senha;
- senha segura gerada localmente;
- consulta automática do IP público;
- tentativa de encaminhamento de porta por UPnP;
- atalho para configurar o Firewall do Windows;
- inicialização opcional junto com o Windows;
- operação automática em segundo plano pela bandeja do sistema;
- executável único e autocontido;
- interface Fluent inspirada no Windows 11;
- código aberto sob licença MIT.

## Começar

### Baixar

Baixe o artefato `ProxyGen-win-x64` na execução mais recente do [GitHub Actions](https://github.com/uaisystems/proxygen/actions/workflows/build.yml) ou compile localmente.

### Usar

1. Abra `ProxyGen.exe`.
2. Escolha usuário, senha e porta — `1080` é o padrão.
3. Clique em **Iniciar proxy** e confirme a solicitação do Firewall do Windows na primeira vez.
4. Mantenha a opção UPnP habilitada para tentar configurar o roteador automaticamente.
5. Copie o endereço gerado para a aplicação que consumirá o proxy.

Depois da primeira configuração, o ProxyGen inicia com o Windows, reabre o proxy e fica na bandeja do sistema automaticamente. Fechar a janela apenas a oculta; use **Encerrar** no menu do ícone próximo ao relógio para desligar completamente.

> [!NOTE]
> O Windows exige uma confirmação administrativa uma única vez para criar a regra de firewall. Essa confirmação não pode ser automatizada com segurança. Depois que a regra existe, reinicializações e reconexões não pedem nova permissão enquanto a porta não for alterada.

> [!IMPORTANT]
> Nunca publique o endereço gerado. Ele contém as credenciais de acesso ao seu computador.

## Rede, roteador e CGNAT

Para receber conexões externas, a porta TCP escolhida precisa chegar ao seu PC:

```text
Aplicação remota
       │
       ▼
IP público : porta
       │
       ▼
Roteador / encaminhamento TCP
       │
       ▼
ProxyGen no PC ──────► Internet pelo IP residencial
```

O ProxyGen tenta criar o encaminhamento via UPnP. Se o log informar falha, configure-o manualmente no roteador.

Conexões sob CGNAT normalmente não aceitam acessos diretos da internet. Compare o IP WAN do roteador com o IP público exibido pelo ProxyGen. Faixas privadas ou compartilhadas, especialmente `100.64.0.0/10`, indicam que pode ser necessário solicitar um IPv4 público à operadora.

### Túnel para o PromoGen (sem abrir porta, funciona com CGNAT)

Em vez de esperar conexões, o ProxyGen pode ligar **para** o servidor do [PromoGen](https://promogen.uaisystems.com.br) e manter um túnel aberto (WebSocket seguro). Nada precisa ser aberto no roteador.

1. No PromoGen: **Configurações → WhatsApp → IP fixo → Gerar chave do ProxyGen**.
2. No ProxyGen: cole a chave (`pgt1...`) no cartão **PromoGen** e clique em **Conectar ao PromoGen**.
3. No PromoGen: **Testar conexão** mostra o IP de saída, que é o da sua casa.

O servidor só pode pedir conexões para endereços públicos da internet nas portas 80, 443 e 5222. Rede local, roteador e o próprio PC ficam bloqueados. A chave fica em `settings.json`; trocar a chave no PromoGen desconecta este PC na hora.

## Segurança

- Use uma senha longa, exclusiva e gerada pelo aplicativo.
- Compartilhe a URL somente com o serviço autorizado.
- Remova o encaminhamento de porta quando não precisar mais do proxy.
- Mantenha Windows e roteador atualizados.
- Troque as credenciais imediatamente se a URL vazar.
- Não use o software para violar termos de serviço, privacidade ou legislação aplicável.

As configurações são armazenadas localmente em `%LOCALAPPDATA%\ProxyGen\settings.json`. Consulte a [política de segurança](SECURITY.md) para reportar vulnerabilidades.

## Desenvolvimento

Requisitos:

- Windows 10/11;
- [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
git clone https://github.com/uaisystems/proxygen.git
cd proxygen
dotnet restore
dotnet build .\ProxyGen\ProxyGen.csproj --configuration Release
dotnet run --project .\tests\ProxyGen.ProtocolTest\ProxyGen.ProtocolTest.csproj --configuration Release
.\build.cmd
```

O executável será criado em `dist\ProxyGen.exe`.

## Estrutura

```text
ProxyGen/                       Aplicativo WinForms e servidor SOCKS5
├── Assets/                    Logo e ícone do executável
├── MainForm.cs                Interface e fluxo principal
├── Socks5Server.cs            Protocolo, autenticação e transporte
├── NetworkServices.cs         IP público, UPnP e firewall
└── FluentControls.cs          Controles visuais Windows 11
tests/ProxyGen.ProtocolTest/   Teste funcional sem dependências externas
docs/assets/                   Imagens da documentação
```

## Contribuir

Issues e pull requests são bem-vindos. Leia [CONTRIBUTING.md](CONTRIBUTING.md) e o [Código de Conduta](CODE_OF_CONDUCT.md) antes de começar.

## Limitações

- UPnP depende do suporte e da configuração do roteador.
- CGNAT pode impedir conexões externas mesmo com a porta configurada.
- O executável de desenvolvimento não é assinado digitalmente e pode acionar o SmartScreen.
- Um IP consistente não garante aceitação por serviços externos; regras e políticas desses serviços continuam válidas.

## Licença

Distribuído sob a [licença MIT](LICENSE). Copyright © 2026 Uai Systems Dev.
