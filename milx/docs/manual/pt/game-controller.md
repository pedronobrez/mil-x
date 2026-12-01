---
title: Revisando com um controle de videogame
section: Reviewing
order: 26
summary: Um DualSense (ou qualquer controle que o SDL conheça) como instrumento de revisão e para conduzir a aplicação inteira — os dois mapas de botões, a barra de luz pela confiança, a vibração, os gestos do touchpad, o teclado na tela e o navegador de arquivos.
---

# Revisando com um controle de videogame

Uma passada de revisão são alguns milhares de pequenas decisões tomadas com os olhos na evidência.
Um controle de videogame mantém as duas mãos paradas e os olhos na tela: o veredito fica sob o
polegar direito, a navegação sob o esquerdo, a vista de retenção nos analógicos e gatilhos, e o
próprio controle devolve informação pela barra de luz e pela vibração. O MIL-X lê um **DualSense**
de PlayStation por inteiro — touchpad e os dois motores incluídos — e qualquer outro controle que
o SDL conheça, pelas mesmas posições de botão.

No modo revisão o controle age onde as teclas de revisão agem: no workspace Analytics, ou com a
tabela de íons na sua própria janela (veja [[review-tags]]). No modo navegação ele conduz todo o
resto. Ele é ignorado enquanto outra aplicação está à frente, para que um controle esquecido na mesa
não faça nada por trás de um navegador.

## Conectando

Pareie o DualSense com o macOS uma vez: segure **PS** e **Create** até a barra de luz piscar e
escolha-o em Ajustes do Sistema ▸ Bluetooth. Um cabo USB-C também funciona, com latência menor.

O MIL-X lê controles pelo **SDL2**, que ele carrega ao iniciar. Instale com `brew install sdl2`;
um bundle construído num Mac que o tenha leva a sua própria cópia. Sem o SDL2 todo o resto funciona
como antes e a janela do controle diz o que falta. **View ▸ Game controller (DualSense)…**, ou
*Mapa dos botões* no menu do controle (**Options**), abre essa janela.

## O que os botões fazem, na tela

Enquanto há um controle conectado, uma faixa fica no pé da janela principal, como num jogo de
console: o modo, a área em que o foco está e o que cada botão faz *agora*. Ela muda com o controle
que tem o foco — ✕ diz *Apertar* num botão, *Digitar* num campo, *Revisar daqui* na tabela de
íons — e segurar L1 a troca pela segunda camada, de modo que os acordes são lidos na tela em vez de
decorados.

## O mapa

A janela do controle desenha o controle com cada botão rotulado, ao vivo: um botão apertado acende,
os analógicos se movem, os dedos no touchpad aparecem, e segurar L1 traz a segunda camada para a
frente. Os rótulos vêm da mesma tabela com que o controle é lido, de modo que o desenho não pode
descrever um mapa que o controle não tem. Ele segue o idioma do manual.

| Controle | Sozinho | Com L1 segurado |
| --- | --- | --- |
| ✕ Xis | Confirmar e avançar (de novo numa feature já confirmada: retira a confirmação e fica nela) | Tag: espectro de baixa qualidade |
| ○ Círculo | Anotação errada e avançar (de novo numa feature já rejeitada: retira e fica nela) | Tag: coeluição |
| □ Quadrado | Ampliar a amostra em foco | Tag: sobreanotação |
| △ Triângulo | Reintegrar todas as amostras com a janela das caixas | Reintegrar só esta amostra |
| Direcional → / ← | Próxima / anterior feature (segurado: repete) | Próximo / anterior workspace: sai da revisão |
| Direcional ↑ | Próxima não revisada | |
| Direcional ↓ | Janela de integração de volta à do run | Limpar tags |
| R1 | Próxima aba de evidência | Aba de evidência anterior |
| L3 / R3 | Restaurar a vista de RT / zoom nos picos | |
| Create | Desfazer | Refazer |
| Options | O menu (segurar: modo navegação) | Salvar revisão |
| Mute | Vibração liga e desliga | |
| Clique do touchpad | Fixar a janela / guardar a medida | |

L1 é uma tecla de shift e nunca age sozinho. As tags mais brandas não avançam para a próxima
feature: elas pedem uma segunda olhada. **PS** fica de fora porque o macOS abre o Launchpad com
ele; desligue isso em Ajustes do Sistema ▸ Controles de Jogo se atrapalhar.

Os controles analógicos:

- **Analógico esquerdo** — cima e baixo percorrem as features, mais rápido quanto mais empurrado,
  para o polegar direito ficar nos botões de veredito; esquerda e direita deslocam o tempo de
  retenção dos painéis de pico, devagar perto do centro e rápido na borda.
- **Analógico direito** — esquerda e direita mudam a amostra em foco; cima e baixo viram as
  páginas dos painéis.
- **L2 / R2** — zoom out e in; a pressão é a velocidade.
- **L1 segurado + os dois analógicos** — as duas bordas da janela de integração, uma sob cada
  polegar: o analógico esquerdo move onde ela começa, o direito onde termina. Um toque leve move um
  milésimo de minuto por vez, o curso todo atravessa a vista; um "clique" tátil marca cada
  cruzamento das bordas do próprio run e do ápice. A janela é desenhada em todos os painéis e
  escrita nas caixas de integração enquanto se move, então **△** aplica exatamente o que está na
  tela a todas as amostras — ou, com L1 ainda segurado, à amostra em foco.


## Dois modos: revisão e navegação

O controle tem dois mapas. O **modo revisão** é o de cima: uma passada feature a feature pela tabela
de íons. O **modo navegação** conduz a aplicação inteira — todo workspace, todo diálogo, todo campo
— sem mouse e sem teclado. Segure **Options** por um instante para trocar, ou escolha a primeira
linha do menu; **✕ na tabela de íons**, no modo navegação, inicia a revisão na feature selecionada,
como apertar o play. O MIL-X também troca sozinho: entrar no
workspace Analytics com um resultado carregado inicia o modo revisão, sair dele inicia a navegação,
e qualquer diálogo à frente é sempre navegado. A barra de luz fica branca no modo navegação.

Duas coisas impedem que a revisão vire um lugar de onde o controle não sai. No modo revisão,
**L1 + direcional → / ←** vai ao workspace seguinte ou anterior, o que encerra a revisão. E L1 / R1
no modo navegação *atravessam* o Analytics sem iniciar a revisão: o controle continua um controle
remoto ali, com o foco na tabela de íons, até ✕ ser apertado nela ou Options ser segurado.

### O menu (Options)

Um toque em **Options**, em qualquer modo, abre uma lista só com tudo o que pode ser feito de onde
você está — o que o menu de pausa é para um jogo:

- **Agora** — iniciar ou sair da revisão, salvá-la, pular para a próxima feature não revisada;
- **Ir para** — cada área da tela pelo nome; escolher uma põe o foco nela;
- **Nesta tela** — cada botão, chave e campo do workspace sob o nome da sua área. Um botão é
  apertado pela lista (uma chave mostra ☑ ou ☐); um campo (→) recebe o foco;
- **Workspaces**, as chaves do próprio **controle** (o mapa dos botões, a vibração) e todos os
  comandos da **barra de menus** com o seu caminho, os projetos recentes incluídos.

✕ executa a linha, ○ fecha, **L1 / R1** pulam de seção em seção; o que não pode ser feito no
momento aparece esmaecido e é pulado. A lista é lida da janela como ela está, então nunca oferece
o que não existe. No modo revisão é assim que a barra de ferramentas é alcançada sem sair da
revisão: Options, escolha *Split isomer* ou *Export reviewed table…*, e você está de volta na
feature.

### Áreas

A tela é lida como um punhado de **áreas** com nome, não como oitenta controles soltos: no
Analytics, *Lote e exportação*, *Filtros*, *Tabela de íons*, *Veredito*, *Grade de picos*,
*Integração*, *Painéis de pico* e *Evidência*; no Explorer, *Exibição*, *Amostras e canais*, *Traço
e canal*, *Cromatograma*, *Scan e seleção*, *Espectro* e *Picos e ferramentas*; no Method, *Arquivo
do método* e uma área por seção do formulário (*Tipo de dado*, *Detecção de picos*,
*Identificação*…); no Samples, *Ações das amostras* e *Tabela de amostras*; no Statistics, *Conjunto
de dados*, *Análises* (a lista de páginas) e os painéis de cada página sob os seus próprios títulos.
A barra de menus, as abas de workspace, o log e o progresso do run também são áreas.
**L2 / R2** saltam para a área anterior e a seguinte — o nome aparece ao lado dela por um instante,
com um contorno — e cada área lembra onde o foco estava, então voltar cai onde você saiu. O
direcional se move *dentro* da área em que está e só sai dela quando não há mais nada naquela
direção.

| Controle | Modo navegação |
| --- | --- |
| Direcional | numa tabela ou lista ↑ ↓ percorrem as linhas, e saem dela depois da primeira e da última; em qualquer outro lugar o foco vai para o controle mais próximo naquela direção, primeiro dentro da área |
| Analógico esquerdo | sempre move o foco para o controle mais próximo, tenha o foco o que tiver |
| L2 / R2 | área anterior / seguinte da tela |
| ✕ Xis | aperta o que tem o foco: um botão, uma caixa de seleção, uma aba, um item de lista; abre um drop-down; num campo de texto, abre o teclado na tela; na tabela de íons, inicia a revisão; numa caixa numérica, numa célula ou numa linha de árvore, veja abaixo |
| ○ Círculo | voltar: fecha um drop-down, um menu, um diálogo, um painel ampliado |
| □ Quadrado | apaga num campo de texto, sobe uma pasta no navegador de arquivos; **L1 + □** abre o menu de contexto do que tem o foco (ou do que está sob o cursor) |
| △ Triângulo, Options | o menu |
| L1 / R1 | workspace anterior / seguinte; num diálogo, as suas abas. L1 tocado sozinho; segurado, é a segunda camada |
| Create | próximo controle na ordem de leitura; **L1 + Create** o anterior |
| Analógico direito | rola o que está sob o foco (ou sob o cursor); numa caixa de número, gira o número |
| Touchpad | um trackpad: um dedo move um cursor, um clique clica, um clique segurado e movido arrasta; **L1 + clique** é um ⇧-clique, então um ⇧-arrastar num painel de pico desenha uma janela de integração como com o mouse |

Três tipos de controle têm o seu próprio jeito:

- **Caixa numérica** (os parâmetros do Method, a suavização do Explorer). Passar por cima nunca muda
  o valor. **✕** entrega o direcional à caixa, que fica preenchida: **↑ ↓** somam e tiram um passo,
  **▸ ◂** dez passos; **✕** de novo abre o teclado para digitar o número, **○** termina.
- **Tabela editável** (a tabela de amostras, a do assistente de novo projeto). **↑ ↓** percorrem as
  linhas e **◂ ▸** as colunas, com a moldura na célula; passada a primeira ou a última coluna, o
  foco sai da tabela. **✕** age sobre a célula: abre o drop-down, marca a caixa, ou abre o teclado
  para o texto — o que foi digitado é gravado ao fechar o teclado com *Done*, e um texto que não é
  um valor da coluna (uma palavra numa coluna de números) não muda nada.
- **Árvore** (amostras e canais do Explorer). Cada linha é uma parada: **↑ ↓** vão de linha em
  linha, **▸** abre a linha, **◂** fecha ou sobe para a linha de cima. **✕** marca ou desmarca o
  canal; numa amostra ou arquivo, seleciona e abre.

Quando um diálogo fecha, a janela de baixo volta para a frente e o foco volta para ela.

O foco aparece como uma moldura grossa e luminosa que desliza de um controle ao outro e continua
sobre ele quando a janela muda de tamanho ou um divisor é movido; ela só é desenhada enquanto há um
controle conectado. Para onde ele
vai é decidido pela geometria, como numa televisão: entre os controles na tela que estão por inteiro
na direção apertada, o mais próximo ao longo dela, com a distância lateral contando em dobro para
que o movimento fique na sua linha ou coluna. Só o que se vê recebe foco; uma faixa mais larga que a
janela (os filtros) rola conforme o foco anda por ela. Passar por um drop-down ou por uma caixa de
número nunca muda o valor: ✕ abre o primeiro, o analógico direito gira a segunda.

**Digitar.** Xis num campo de texto abre um teclado de botões, com os acentos do português: o
direcional move entre as teclas, Xis digita, Quadrado apaga, Círculo cancela (o texto volta ao que
era), *Done* o mantém, *↵ Enter* o mantém e aperta Enter no campo, para um filtro ou uma busca.

**Arquivos.** Os painéis de abrir e salvar do próprio macOS vivem fora da aplicação, onde um
controle não chega. Enquanto o controle tiver sido usado nos últimos vinte segundos, o MIL-X
responde a todo diálogo de arquivo com o seu próprio navegador: Xis entra numa pasta ou escolhe um
arquivo (ou o marca, quando vários podem ser escolhidos), Quadrado sobe, os lugares — Home, Desktop,
Documents, Downloads, Volumes — estão no fim da lista, e uma pasta de dados como um `.d` da Agilent é
escolhida como arquivo. Um salvamento pede o nome pelo teclado. Com o mouse, os painéis de sempre
voltam.

**Menus.** A barra de menus é feita para um ponteiro; o menu lista todos os seus comandos, cada
um com o seu caminho, os indisponíveis no momento mostrados e pulados, os projetos recentes
incluídos.

O que o modo navegação não alcança: a barra de menus do macOS no topo da tela e outras aplicações.
Tudo dentro das janelas do MIL-X é alcançável.

## A barra de luz: confiança, depois o veredito

Antes de você julgar uma feature, a barra de luz mostra o quanto a anotação merece crédito, do
vermelho ao verde passando pelo âmbar, com menos da metade do brilho: está ali para dizer onde
olhar antes de decidir. Depois que a feature recebe um veredito, ele toma a barra com brilho
total — verde puro para **confirmada**, vermelho puro para **anotação errada** — seja dado pelo
controle, pelo teclado ou pelo mouse. As tags mais brandas (baixa qualidade, coeluição,
sobreanotação) não mudam a cor. Desfeito o veredito, a cor da confiança volta. A janela do controle
mostra o número, as suas partes e o veredito.

O índice multiplica duas metades. A metade da **anotação** é como o nome foi obtido — um match
espectral completo, uma sugestão de score baixo, só a massa, ou nada — escalada pelo score total do
MS-DIAL, e menor sem MS/MS. A metade do **pico** é se há um pico cromatográfico por trás: o
sinal-ruído em escala log (3 não conta nada, 100 conta tudo) e o percentual de preenchimento. Vêm
então duas penalidades: um íon que o run marcou como isótopo de outro (pela metade), e uma feature
que os brancos também carregam (até 0,3 com o branco a 50 % das amostras). A anotação pesa mais,
porque a luz é sobre o nome: um pico perfeito sem nome aparece vermelho.

É um **índice de triagem**, feito para ordenar a atenção. Ele não foi calibrado contra um conjunto
de identidades conhecidas e não deve ser relatado como uma probabilidade.

## A vibração

Cada padrão significa uma coisa:

| Sentido | Significa |
| --- | --- |
| um toque quase imperceptível ao chegar | a confiança da nova feature é alta |
| um toque mais firme ao chegar | média |
| duas batidas fortes ao chegar | baixa: olhe antes de apertar ✕ |
| um toque seco, depois a chegada | confirmada |
| duas batidas curtas, depois a chegada | anotação errada |
| um pequeno "clique" enquanto desenha a janela | uma borda cruzou a borda do próprio run ou o ápice |
| um toque duplo na régua | os dois picos estão a uma distância conhecida |
| uma vibração longa | o fim da lista, ou todas as features do filtro revisadas |
| uma vibração grave | a ação não pôde ser feita (nada selecionado, sem janela, um resultado exportado) |

A intensidade é ajustada na janela do controle; **Mute** no controle liga e desliga.

## Desenhando uma janela de integração com dois dedos

Com os painéis de pico na tela, ponha dois dedos no touchpad. No modo navegação, em Analytics,
isso já inicia a revisão, porque dois dedos nunca são o cursor. A largura do touchpad representa a
faixa de retenção que a amostra em foco mostra, então o dedo da esquerda é o início da janela e o da
direita o fim, e uma janela tracejada marcada *touchpad* os acompanha em todos os painéis. Um
"clique" tátil marca cada cruzamento das bordas do próprio run e do ápice. **Clique** no touchpad
para fixar a janela na faixa de integração; levantar os dedos sem clicar a cancela. Depois **△** a
aplica a todas as amostras, ou **L1 + △** só à amostra em foco — a mesma reintegração de
[[reintegration]], com as mesmas definições de altura e área.

## Medindo Δm/z com dois dedos

Com a aba de evidência **MS/MS** ou **Isotopes** à mostra, segure **L1** ao pousar os dois dedos e
o gesto vira uma régua (o L1 pode ser solto depois que eles pousam). Sem L1, dois dedos sempre
desenham a janela de integração, seja qual for a aba à mostra. Cada dedo
se prende a um pico — o mais alto dentro de um pequeno raio, porque o pico que vale medir é o que se
destaca — e a janela do controle desenha o espectro na mesma faixa do touchpad, com os dois picos
marcados. A distância recebe um nome quando bate, dentro da tolerância de centroide do run (MS1 em
Isotopes, MS2 em MS/MS):

- o espaçamento do ¹³C nas cargas 1 a 4 (1,00335/z), que lê o estado de carga de um envelope;
- as perdas neutras comuns — H₂O, NH₃, CO, CO₂, HCOOH, fosfocolina (183,066), fosfoetanolamina
  (141,019), serina (87,032), fosfosserina (185,009), fosfato de inositol + NH₃ (277,056), hexose,
  desoxi-hexose, glicerol — e CH₂, C₂H₄ e H₂ ao longo de uma cadeia;
- as diferenças entre os adutos usuais: Na/H, K/H, K/Na, NH₄/H, Cl⁻ e formiato contra a
  desprotonação.

O erro vem em mDa e em ppm do íon mais pesado. Clicar no touchpad escreve a leitura na linha de
status.

## Quando não responde

- **A janela diz que o SDL2 não foi encontrado** — `brew install sdl2`, ou aponte `MILX_SDL2_PATH`
  para `libSDL2-2.0.0.dylib` ([[environment-variables]]).
- **Os botões funcionam mas nada vibra pelo Bluetooth** — o SDL precisa da 2.0.18 ou mais nova para
  a vibração sem fio do DualSense; atualize, ou use o cabo.
- **Nada acontece** — o controle só age enquanto o MIL-X é a aplicação ativa, e o modo revisão só
  com um resultado carregado no Analytics. A faixa no pé da janela diz em que modo ele está.
- **Para mantê-lo desligado** — desmarque *Usar o controle* na sua janela, ou inicie com
  `MILX_GAMEPAD=0`.
