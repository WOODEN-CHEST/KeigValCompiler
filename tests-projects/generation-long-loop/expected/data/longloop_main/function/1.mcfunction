scoreboard players set #kgvl kgvl.longloop_1 0
scoreboard players set #kgvl kgvl.longloop_2 0
function longloop_main:2
tellraw @a ["","Counted to ",{score:{name:"#kgvl",objective:"kgvl.longloop_1"}}]
