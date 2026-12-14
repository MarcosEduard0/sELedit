# elements.data atual (0x3000025C)

Abra `sELedit/bin/Release/sELedit NanoTech.exe` e use **Abrir elements.data**
para selecionar `entradas/dados/elements.data`. Tambem e possivel passar o
caminho do arquivo como primeiro argumento do executavel. Nao e necessario
configurar tasks ou PCKs para ler as listas desse arquivo.

Os valores mapeados podem ser editados diretamente na coluna de valores.
Use **Save As** para gerar outra copia. **Save Elements** grava no caminho
aberto e conserva o backup `.bak` ja previsto pela interface.

## Entrada validada

- SHA-256: `641a07df6529a57cf31faf2cc9fa312ee8d4c6a53ad3a614f7c358d63f82f010`.
- Versao completa: `0x3000025C` (604 na parte baixa).
- Cabecalho preservado: 1.594.364 bytes, incluindo metadados opacos.
- 444 listas, 121.502 registros, compressao MPPC/MPPC2 por registro.
- Cauda de dialogos: 3.425 entradas; leitura validada ate o fim do arquivo.

O leitor anterior tratava os registros como estruturas sem compressao.
O novo leitor escolhe o perfil pela versao completa e verifica contagens,
somas de tamanhos comprimidos, tamanho descomprimido e ID de cada registro.
Versoes comprimidas diferentes sao rejeitadas explicitamente.

## Campos e limites

O perfil foi gerado do `exptypes.h` e da ordem de arrays do `elementdataman`
fornecidos no projeto ConduiteDoCosmo. Os tamanhos e offsets gerados foram
conferidos pelo compilador C++ contra esse header. O header de referencia
e mais recente que a entrada: igualdade de tamanho nao substitui validacao
semantica de cada campo no cliente do jogo.

425 listas usam o layout do header (421 possuem registros na entrada).
19 possuem tamanho diferente; nelas o editor expoe o prefixo de
identificacao e preserva o restante em `unmapped_data`, somente para leitura:

```text
22 FLYSWORD_ESSENCE             38 MONSTER_ESSENCE
57 NPC_ESSENCE                 68 RECIPE_ESSENCE
94 PET_EGG_ESSENCE            192 TASK_DICE_BY_WEIGHT_CONFIG
250 RUNE_ITEM_ESSENCE         252 RUNE_UPGRADE_CONFIG
264 SIMULATOR_ITEM_LIST_CONFIG
266 PRODUCTION_LINE_CONFIG   277 CAPTURE_ITEM_ESSENCE
348 ACROSS_SERVER_MATCH_CONFIG
373 ACTIVITY_CONSUMPTION_CONFIG
374 ACTIVITY_SHOP_CONFIG     377 MATERIAL_REFINE_ESSENCE
380 LDBATTLE_TRANSFER_POINT_CONFIG
381 HUAZHAO_ACTIVITY_CONFIG
433 UNKNOWN_433_CONFIG       435 UNKNOWN_435_CONFIG
```

Os indices acima comecam em zero, como na selecao de listas da interface.
Campos que o proprio header identifica como desconhecidos tambem conservam
seus nomes/bytes, sem atribuir significados inventados.

Para este formato, a interface usa os campos do perfil diretamente. Paineis
de relacionamentos, tooltips e assistentes que dependem dos indices da
versao antiga nao sao acionados. Dialogos sao exibidos para leitura.
O atlas de icones, cores, descricoes, skills e buffs pode ser carregado dos
PCKs fornecidos. O leitor reconhece offsets de 64 bits e indices de 284/288
bytes do formato 0x00020003, preservando a leitura antiga com indices de 276
bytes. Os PCKs sao abertos somente para leitura.
Nas listas com `file_icon` ou `file_icon1` mapeado, o nome do arquivo vincula
o item ao recorte de 32x32 do atlas, tanto na lista como na previa do item.
A busca normaliza diretorios, barras e maiusculas/minusculas.

Tasks v240 e os layouts atuais de gshop/gshop1 ainda nao sao suportados pelas
bibliotecas antigas. O menu mostra **Avisos de carregamento**, com os detalhes
tambem em `carregamento.log`. Falhas nesses recursos auxiliares nao bloqueiam
o elements. A tela de configuracao rejeita Gshop.data apontando para Tasks.data.
O uso do elements editado no cliente/servidor do jogo nao foi validado.

## Gravacao

Registros sem alteracao mantem seus bytes comprimidos originais. Registros
alterados sao comprimidos novamente e descomprimidos para conferencia antes
da gravacao. Cabecalho, listas vazias, ordem e dialogos sao preservados.
IDs duplicados e registros de tamanho incorreto impedem a gravacao.
O arquivo e escrito em um temporario e so substitui o destino apos terminar.
A conversao por arquivos de regras de versoes antigas e bloqueada para este formato.

## Evidencias e testes

- `investigacao/elements-lists.json`: limites, contagens e tamanhos de listas.
- `investigacao/elements-profile.json`: comparacao de tamanhos e hashes do fonte/perfil.
- `investigacao/validation-elements.json`: validacao independente das edicoes.
- `tools/generate_elements_profile.py`: geracao do perfil; requer pycparser e g++.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tests/Test-Elements.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests/Test-ElementsUi.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests/Test-ElementsUi.ps1 -BuildDirectory sELedit/bin/Debug -ConfiguredResources
powershell -NoProfile -ExecutionPolicy Bypass -File tests/Test-Pck.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests/Test-Startup.ps1 -BuildDirectory sELedit/bin/Release
```

Os testes usam saidas isoladas em `tests/bin`, preservando a entrada original.
A copia sem edicoes deve ter SHA-256 identico ao original. As edicoes de teste
incluem Unicode em nomes, um registro MPPC2, releitura e protecao do destino
quando existem IDs duplicados. Um decoder Python independente tambem
conferiu que apenas quatro nomes foram alterados e os demais blocos comprimidos,
o cabecalho e os dialogos permaneceram identicos.
