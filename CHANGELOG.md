# Changelog

Todas as mudanças relevantes serão documentadas neste arquivo. O projeto segue [Semantic Versioning](https://semver.org/lang/pt-BR/).

## [Unreleased]

### Adicionado

- túnel reverso para o PromoGen (WebSocket seguro): funciona atrás de CGNAT, sem abrir porta; só destinos públicos nas portas 80, 443 e 5222;

- servidor SOCKS5 residencial com autenticação por usuário e senha;
- descoberta de IP público;
- tentativa de encaminhamento automático de porta por UPnP;
- integração com o Firewall do Windows;
- inicialização opcional junto com o Windows;
- configuração automática do firewall na primeira execução;
- inicialização automática e operação pela bandeja do sistema;
- interface inspirada no Fluent Design do Windows 11;
- logo e ícone próprios;
- teste automatizado de autenticação, `CONNECT` e tráfego bidirecional.
