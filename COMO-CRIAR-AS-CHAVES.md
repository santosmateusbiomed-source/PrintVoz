# Como criar as suas chaves (uma vez só)

O PrintVoz usa dois serviços de internet. Cada pessoa usa **a própria chave**, criada na própria conta. A chave é como uma senha: não envie para ninguém e não publique.

Você só precisa das chaves das funções que quiser usar:

| Função | Serviço | Preço | Precisa de chave? |
|---|---|---|---|
| Print, gravador de áudio | nenhum | grátis | Não |
| Ditado por voz | Groq | plano grátis | Sim, do Groq |
| Nome automático do print | Anthropic (Claude) | pago por uso, centavos | Opcional (sem ela o print sai só com número e data) |

## 1. Chave do Groq (ditado por voz, grátis)

1. Abra <https://console.groq.com/keys> e entre (pode usar a conta do Google).
2. Clique em **Create API Key**, dê um nome (por exemplo, PrintVoz) e confirme.
3. **Copie a chave agora** (começa com `gsk_`). Ela só aparece uma vez.
4. No PrintVoz, passe o mouse na bolinha do print e clique na **engrenagem**.
5. Cole no campo **Chave do Groq** e clique em **Salvar**.

O plano grátis tem limite de uso por hora. Para ditar bastante tempo seguido, o limite pode aparecer em alguns casos; se isso acontecer, o programa mostra um aviso.

## 2. Chave da Anthropic / Claude (nome automático do print, opcional)

1. Abra <https://console.anthropic.com> e crie a conta ou entre.
2. Em **Plans & Billing**, adicione crédito (um valor pequeno, como US$ 5, dura muito: cada print custa uma fração de centavo).
3. Vá em **Settings > API Keys** (<https://console.anthropic.com/settings/keys>) e clique em **Create Key**.
4. **Copie a chave** (começa com `sk-ant-`). Ela só aparece uma vez.
5. Na engrenagem do PrintVoz, cole em **Chave da Anthropic** e clique em **Salvar**.

Atenção: a API da Anthropic é cobrada à parte da assinatura do Claude (claude.ai). Assinar o Claude não dá crédito de API.

Se não quiser a descrição, desmarque "Descrever o print automaticamente" na engrenagem. Nesse caso nada do print sai do seu computador.

## Dicas

- As chaves ficam guardadas só no seu usuário do Windows, criptografadas.
- Perdeu a chave? Crie outra no mesmo site e apague a antiga.
- Se uma chave vazar, apague-a no site do serviço na hora e crie uma nova.
- Se algo falhar: botão direito na bolinha > **Abrir registro (log) para diagnóstico**.
