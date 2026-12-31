# Publicar uma versão

## Uma única vez

Em **Settings → Secrets and variables → Actions → New repository secret**, cadastre:

- **Nome:** `NEXO_DOCK_UPDATE_PRIVATE_KEY`
- **Valor:** o conteúdo inteiro de `chave-privada-atualizacao.pem`, incluindo as linhas `BEGIN` e `END`

A chave precisa ser a original: a parte pública dela está dentro de todos os aplicativos instalados. Guarde uma cópia fora do computador. **Sem ela, quem já usa o Nexo Dock deixa de receber atualizações.** Nunca a coloque no repositório.

## A cada versão

1. Aumente `Version` em `Directory.Build.props`: correção `1.5.1`, novidade `1.6.0`, mudança incompatível `2.0.0`.
2. Descreva as mudanças no topo de `docs/HISTORICO.md`, em uma seção `## 1.5.1`. Esse texto aparece na janela de atualização.
3. Envie para a `main` e crie a tag:

   ```
   git tag v1.5.1
   git push origin main v1.5.1
   ```

   Sem usar o terminal: **Actions → Compilar e publicar → Run workflow**, com a `main` selecionada. A tag é criada automaticamente.

## O que acontece

O fluxo `.github/workflows/release.yml` roda em um Windows limpo e para no primeiro erro:

1. Confere se a tag, a versão e o histórico combinam e se a versão ainda não foi publicada.
2. Roda os testes e gera o instalador e a versão portátil.
3. Instala a versão anterior, atualiza por cima e confere: configurações, instância única, início automático e barra de tarefas.
4. Instala uma versão danificada de propósito e confere se a anterior volta.
5. Assina o manifesto e publica `Nexo-Dock-Setup.exe`, `Nexo-Dock-Portatil.zip`, `SHA256SUMS.txt` e `atualizacao.json`.
6. Em outra máquina, abre a versão anterior, clica no botão e confere se ela se atualizou pelo GitHub.

Envios comuns, sem tag, só compilam e testam. Nada é publicado.

Se o passo 6 falhar, a versão já está no ar: apague a Release e a tag, corrija e publique um número novo.
