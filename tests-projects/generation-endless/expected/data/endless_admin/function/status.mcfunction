execute if data storage endless:main {Stopped:"a1023fe847401edc"} run tellraw @s ["","endless: stopped by ",{storage:"endless:main",nbt:"StoppedBy",interpret:true},", build ","a1023fe847401edc"]
execute if data storage endless:main {Stopped:"a1023fe847401edc"} run return 2
tellraw @s ["","endless: ended, build ","a1023fe847401edc"]
return 0
