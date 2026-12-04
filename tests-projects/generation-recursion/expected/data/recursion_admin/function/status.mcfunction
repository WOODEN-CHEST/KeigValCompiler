execute if data storage recursion:main {Stopped:"60cd5fd8114da4ba"} run tellraw @s ["","recursion: stopped by ",{storage:"recursion:main",nbt:"StoppedBy",interpret:true},", build ","60cd5fd8114da4ba"]
execute if data storage recursion:main {Stopped:"60cd5fd8114da4ba"} run return 2
tellraw @s ["","recursion: ended, build ","60cd5fd8114da4ba"]
return 0
