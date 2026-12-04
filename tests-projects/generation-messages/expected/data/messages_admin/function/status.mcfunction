execute if data storage messages:main {Stopped:"7730dae750767d09"} run tellraw @s ["","messages: stopped by ",{storage:"messages:main",nbt:"StoppedBy",interpret:true},", build ","7730dae750767d09"]
execute if data storage messages:main {Stopped:"7730dae750767d09"} run return 2
tellraw @s ["","messages: ended, build ","7730dae750767d09"]
return 0
