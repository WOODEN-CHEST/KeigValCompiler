execute if data storage bound:main {Stopped:"40805c74c42c5aea"} run tellraw @s ["","bound: stopped by ",{storage:"bound:main",nbt:"StoppedBy",interpret:true},", build ","40805c74c42c5aea"]
execute if data storage bound:main {Stopped:"40805c74c42c5aea"} run return 2
tellraw @s ["","bound: ended, build ","40805c74c42c5aea"]
return 0
