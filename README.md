# PrintVoz

## Há duas versões, escolha a sua

| Versão | Para quem | O que precisa |
|---|---|---|
| [**PrintVoz 2.0**](https://github.com/santosmateusbiomed-source/PrintVoz/releases/tag/v2.0) (nova) | Quer print, ditado, gravador e também controlar a câmera pelo OBS | Windows 10/11 e, para as bolinhas de câmera, o OBS Studio |
| [**PrintVoz 1.0**](https://github.com/santosmateusbiomed-source/PrintVoz/releases/tag/v1.0) | Quer só as bolinhas de print e de voz | Windows 10/11 |

Para trocar de versão, baixe a outra e rode o `INSTALAR.bat` dela.

## O que ele faz

Duas bolinhas discretas, sempre no topo da tela do Windows:

- **Bolinha do print**: um clique (ou **F9**) salva e copia para a área de transferência (Ctrl+V cola) um print com nome `0001 - 2026-12-03 14-32-10 - Planilha custos hospitalares.png` (número - data/hora - descrição de até 5 palavras criada automaticamente).
- **Bolinha do microfone**: um clique (ou **F8**) liga o **ditado por voz**; o texto é digitado em qualquer programa, no campo em que você estiver. Fica vermelha enquanto grava e desliga sozinha após alguns segundos sem fala.

Na versão 2.0 as outras bolinhas ficam recolhidas: clique na **setinha** ao lado da bolinha do print para abrir ou recolher. As bolinhas se arrastam juntas para os cantos da tela, lado a lado ou uma sobre a outra.

## Gravador de áudio (bolinha vermelha no canto do microfone)
- Passe o mouse no microfone: aparece uma bolinha com ponto vermelho (REC).
- Clique nela: grava direto, sem parar e sem cortar, como um gravador de verdade,
  até você clicar de novo. Qualquer clique no microfone ou nela encerra.
- Os arquivos (.wav) ficam em Documentos\PrintVoz (de qualquer computador):
  "Gravação 2026-12-04 14-32-10.wav". Clique no aviso para abrir a pasta.
- O arquivo é salvo aos poucos: se o PC travar, o que já foi gravado fica.
- Ocupa cerca de 2 MB por minuto. Não precisa de internet nem de chave.

## Câmera virtual (versão 2.0, opcional, precisa do OBS Studio)

O PrintVoz usa o OBS Studio, grátis, escondido, só como "motor". Você controla tudo pelas bolinhas.

### Como instalar o OBS (uma vez só)
1. Entre em <https://obsproject.com>, clique em **Windows** e baixe o instalador (versão 28 ou mais nova). Instale.
2. Abra o OBS uma vez. Quando aparecer o **Assistente de configuração**, clique em **Cancelar**.
3. Feche o OBS por completo, inclusive o ícone ao lado do relógio.
4. Instale o PrintVoz 2.0 (`INSTALAR.bat`).
5. Clique na setinha e depois na bolinha da webcam. Na primeira vez o PrintVoz configura o OBS sozinho (cenas, transição suave, câmera virtual) e o abre na bandeja. Pode levar uns 20 segundos.
6. No Meet, Teams ou Zoom, escolha como câmera: **OBS Virtual Camera**.

### Como usar
- **Bolinha da webcam** (ícone de câmera): clique = a sua webcam vai ao vivo. A bolinha vermelha pequena grava a webcam por 1 min 30 s (ou até clicar de novo) e salva em Vídeos\PrintVoz. O vídeo novo já fica escolhido.
- **Bolinha do vídeo** (ícone de play): clique = troca a câmera para o vídeo gravado, com transição suave. A pastinha escolhe outro vídeo.
- Anel verde = a imagem que está saindo na câmera virtual agora. Clicar de novo na bolinha com anel desliga a câmera virtual.
- **Botão vermelho de desligar**: pede para o OBS Studio fechar, mesmo que você o tenha aberto para outra coisa. Se ele estiver gravando ou transmitindo, pode pedir confirmação. O PrintVoz nunca força o fechamento.
- Se o OBS já estiver aberto antes do PrintVoz, feche-o por completo; o PrintVoz o abre de novo já configurado.
- Para esconder essas bolinhas: engrenagem > desmarque a opção.

### Segurança do controle do OBS
O PrintVoz liga o controle remoto do OBS **sempre com senha**, criada no seu computador (ou aproveita a senha forte que o OBS já tiver). Você não precisa digitar nada. Ele altera essa configuração do OBS e guarda uma cópia da anterior.

## Baixar e instalar (Windows 10/11)

1. Escolha a versão na tabela do começo, baixe o `PrintVoz.zip` e extraia.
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
- Desligando essas opções, nada do print nem da voz sai do computador. A câmera virtual entrega a imagem aos programas que você escolher (Meet, Teams, Zoom).
- O programa guarda no seu computador um registro de diagnóstico (log.txt) que inclui o texto ditado.

## Compilar

`COMPILAR.bat` usa o compilador que já vem no Windows (C#, .NET Framework 4); não precisa instalar nada. O código-fonte está em `src/PrintVoz.cs`.

## Limitações

Só Windows (usa APIs do Windows para capturar a tela, gravar o áudio e digitar). Janelas abertas como administrador não recebem o texto do ditado.

## Licença

MIT
