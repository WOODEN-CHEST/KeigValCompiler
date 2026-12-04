execute if data storage bound:main {Stopped:"cdbc233eca1c4052"} run tellraw @s ["","bound: stopped by ",{storage:"bound:main",nbt:"StoppedBy",interpret:true},", build ","cdbc233eca1c4052"]
execute if data storage bound:main {Stopped:"cdbc233eca1c4052"} run return 2
tellraw @s ["","bound: ended, build ","cdbc233eca1c4052"]
return 0
