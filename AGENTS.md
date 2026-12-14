# sELedit

Leia explicitamente o [AGENTS.md central](<../../AGENTS.md>) antes de alterar este repositório, mesmo aberto sozinho no VS Code. Resolva o link a partir deste arquivo, não do diretório corrente. Se não existir, use `PW_WORKSPACE_ROOT/AGENTS.md` quando a variável estiver definida, ou procure `Programas PW/AGENTS.md` entre ancestrais e seus irmãos. Informe se o catálogo estiver indisponível e continue nas partes independentes.

## Arquitetura e referências

Editor de `elements.data` em C#/WinForms, .NET Framework 4.7.2; solução legada com Any CPU/x86 e dependências nativas. Preserve as configurações existentes; não suponha suporte x64 porque outro projeto o usa.

- `sELedit/COMMON/`: listas, leitura/escrita, `CompressedElements.cs` e `MppcCodec.cs`.
- `sELedit/configs/`: perfis, XML e parser PCK; `sELedit/lib/README.md`: bibliotecas nativas locais.
- `sELedit/MainWindow .cs` (com espaço no nome), `SUB_FORM/` e `AssetManager.cs`: UI e recursos.
- `docs/ELEMENTS_V604.md`: entrada, formato, limites e testes atuais; leia antes de alterar o suporte comprimido.
- `entradas/`: dados preservados; `investigacao/`: evidências/perfis; `tools/`: geração; `tests/`: testes e saídas isoladas.
- `sELedit_funcional/`: distribuição existente; não confunda com fontes nem a sobrescreva por efeito colateral.

## Regras do formato

- O perfil comprimido atual é selecionado pela versão completa `0x3000025C`; não aplique layouts só pela parte baixa da versão.
- Preserve bytes comprimidos dos registros intactos, cabeçalho, ordem, listas vazias e diálogos. Recomprima/releia alterações e valide antes da substituição do destino.
- `unmapped_data` e campos desconhecidos não recebem significados inventados. Igualdade de tamanho com header de outra versão não prova semântica.
- Mantenha bloqueios de IDs duplicados, tamanho inválido e conversões incompatíveis. Assistentes baseados nos índices antigos não se aplicam automaticamente ao formato novo.
- Leitura PCK de recursos é somente leitura. Falha em tasks/gshop auxiliares deve permanecer diagnosticável sem impedir a leitura independente do elements.
- Não misture DLLs nativas de arquiteturas diferentes; siga o projeto legado e os `HintPath` reais. Dependências incluem zlib.net, HelixToolkit, DevIL e bibliotecas locais documentadas.

## Compilar e testar

No Developer PowerShell com targeting pack .NET Framework 4.7.2 e dependências restauradas, na raiz:

```powershell
msbuild sELedit.sln /restore /t:Build /p:Configuration=Release "/p:Platform=Any CPU"
powershell -NoProfile -ExecutionPolicy Bypass -File tests/Test-Elements.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests/Test-ElementsUi.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests/Test-Pck.ps1 -BuildDirectory sELedit/bin/Release
powershell -NoProfile -ExecutionPolicy Bypass -File tests/Test-Startup.ps1 -BuildDirectory sELedit/bin/Release
```

Os scripts de teste atuais contêm caminhos locais do compilador Visual Studio; confira-os se o ambiente mudou. `tools/generate_elements_profile.py` requer pycparser e g++. Testes preservam entradas e geram saídas em `tests/bin/`; round-trip sem edição exige SHA-256 idêntico. Uso do arquivo editado no cliente/servidor não está comprovado apenas por esses testes.
