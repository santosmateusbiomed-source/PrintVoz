# PrintVoz

Duas bolinhas discretas, sempre no topo da tela do Windows:

- **Bolinha do print**: um clique (ou **F9**) salva e copia para a área de transferência (Ctrl+V cola) um print com nome `0001 - 2026-12-03 14-32-10 - Planilha custos hospitalares.png` (número - data/hora - descrição de até 5 palavras criada automaticamente).
- **Bolinha do microfone**: um clique (ou **F8**) liga o **ditado por voz**; o texto é digitado em qualquer programa, no campo em que você estiver. Fica vermelha enquanto grava e desliga sozinha após alguns segundos sem fala.

As bolinhas se arrastam juntas para os cantos da tela, lado a lado ou uma sobre a outra.

## Gravador de áudio (bolinha vermelha no canto do microfone)
- Passe o mouse no microfone: aparece uma bolinha com ponto vermelho (REC).
- Clique nela: grava direto, sem parar e sem cortar, como um gravador de verdade,
  até você clicar de novo. Qualquer clique no microfone ou nela encerra.
- Os arquivos (.wav) ficam em Documentos\PrintVoz (de qualquer computador):
  "Gravação 2026-12-04 14-32-10.wav". Clique no aviso para abrir a pasta.
- O arquivo é salvo aos poucos: se o PC travar, o que já foi gravado fica.
- Ocupa cerca de 2 MB por minuto. Não precisa de internet nem de chave.


## Baixar e instalar (Windows 10/11)

1. Baixe o `PrintVoz.zip` em **Releases** e extraia.
2. Dê dois cliques em `INSTALAR.bat` (instala e atualiza a versão anterior; abre junto com o Windows).
3. Se o Windows avisar "protegeu seu computador": *Mais informações > Executar assim mesmo* (o programa não tem assinatura digital paga).

Para remover: `DESINSTALAR.bat`.

## Chaves (cada pessoa usa a sua)

Passo a passo completo: [COMO-CRIAR-AS-CHAVES.md](COMO-CRIAR-AS-CHAVES.md).

Este repositório **não inclui chaves**. Abra a engrenagem (aparece ao passar o mouse na bolinha) e cole:

- **Chave do Groq** (ditado; tem plano grátis): <https://console.groq.com/keys>
- **Chave da Anthropic** (descrição do print; opcional, é paga por uso): <https://console.anthropic.com/settings/keys>

Sem a chave da Anthropic, o print é salvo só com número e data. As chaves ficam guardadas no seu usuário do Windows, criptografadas (DPAPI).

## Privacidade

- Com a descrição automática ligada, o print é enviado à Anthropic para gerar o nome do arquivo.
- Com o ditado ligado, o áudio de cada trecho é enviado ao Groq para transcrição.
- Desligando essas opções, nada sai do computador.
- O programa guarda no seu computador um registro de diagnóstico (log.txt) que inclui o texto ditado.

## Compilar

`COMPILAR.bat` usa o compilador que já vem no Windows (C#, .NET Framework 4); não precisa instalar nada. O código-fonte está em `src/PrintVoz.cs`.

## Limitações

Só Windows (usa APIs do Windows para capturar a tela, gravar o áudio e digitar). Janelas abertas como administrador não recebem o texto do ditado.

## Licença

MIT
