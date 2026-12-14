# Dependencias locais

Estas bibliotecas substituem as referencias a pastas externas da maquina do autor.
O MSBuild copia os assemblies referenciados para a pasta de saida. `DevIL.dll`
e nativa (x86) e tambem e copiada pelo projeto. Execute com a preferencia por
32 bits (Any CPU, padrao do projeto) ou com a configuracao x86.

Origens das DLLs, com revisoes fixas:

- `tasks.dll`: https://github.com/emudevs/sTASKedit/blob/5780a4244242a1ed1b3a49e8c68226323869d95b/tasks/bin/Debug/tasks.dll
- `package.dll`: https://github.com/emudevs/sTASKedit/blob/5780a4244242a1ed1b3a49e8c68226323869d95b/package/bin/Debug/package.dll
- `DevILNet.dll`: https://github.com/LBerianidze/GShopEditorByLuka/blob/25fae5c0a3cba8a7e8c2623a2fafb972e2908c98/GShopEditorByLuka/DevILNet.dll
- `DevIL.dll`: https://github.com/LBerianidze/GShopEditorByLuka/blob/25fae5c0a3cba8a7e8c2623a2fafb972e2908c98/GShopEditorByLuka/DevIL.dll

SHA-256:

```text
tasks.dll    77F943B653B59C2CC31038DE13E16A3C3E091C6E8EF3991492E605F7B150FD5F
package.dll  6DD339FB49344CA2C89210F96E418E63E9C1D49786538C7E2AFE2CA170097240
DevILNet.dll 9F3D57379F337E06DB4935313E2750B00740079249C81902D84F3DACBC996861
DevIL.dll    9C9FBB292C9B1367576583D634754B72784B8D827483541385150132031260EB
```

`LBLIBRARY.dll` e `colorprogressbar.dll` ja estao na pasta do projeto.
`zlib.net` usa a referencia NuGet 1.0.4 configurada no projeto.

Compile com o MSBuild do Visual Studio, com suporte a desktop .NET e o
targeting pack do .NET Framework 4.7.2 instalado. No Developer PowerShell:

```powershell
msbuild sELedit.sln /restore /t:Rebuild /p:Configuration=Debug
```

O executavel gerado e `sELedit/bin/Debug/sELedit NanoTech.exe`.
Na primeira abertura, sem `Settings.xml`, a interface permite configurar os
caminhos dos arquivos do jogo pelo botao de configuracoes. O XML e criado
ao salvar. Os arquivos auxiliares de `resources` sao carregados quando
disponiveis; sua ausencia nao impede a abertura da janela.

Teste de abertura, configuracao e gravacao/releitura do XML em pastas isoladas:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tests/Test-Startup.ps1
```
