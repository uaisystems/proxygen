# Política de segurança

## Versões suportadas

Enquanto o projeto estiver antes da versão `1.0`, apenas a revisão mais recente da branch `main` recebe correções de segurança.

## Reportar uma vulnerabilidade

Não abra uma issue pública para vulnerabilidades que possam expor proxies, credenciais ou máquinas de usuários.

Use o recurso **Security → Report a vulnerability** do GitHub para enviar um relato privado. Inclua:

- impacto observado;
- passos mínimos para reprodução;
- versão ou commit afetado;
- sugestão de correção, se houver.

Evite incluir credenciais reais, IPs residenciais ou dados de terceiros. Procuraremos confirmar o recebimento em até sete dias.

## Escopo importante

O ProxyGen abre um serviço de rede no computador do usuário. Uma senha forte, firewall, encaminhamento de porta controlado e atualizações do Windows são parte do modelo de segurança. Nunca publique o endereço SOCKS5 gerado em canais públicos.
