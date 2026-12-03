scoreboard players set #kgvl kgvl.bound_0 -1
execute store result score #kgvl kgvl.bound_1 run function bound_main:2
scoreboard players set #kgvl kgvl.bound_0 -2
execute store result score #kgvl kgvl.bound_2 run function bound_main:2
scoreboard players set #kgvl kgvl.bound_0 3
execute store result score #kgvl kgvl.bound_3 run function bound_main:2
tellraw @a ["","Totals: ",{score:{name:"#kgvl",objective:"kgvl.bound_1"}},", ",{score:{name:"#kgvl",objective:"kgvl.bound_2"}}," and ",{score:{name:"#kgvl",objective:"kgvl.bound_3"}}]
