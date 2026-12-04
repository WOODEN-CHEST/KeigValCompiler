function flow_main:31
data modify storage flow:main Stopped set value "532efd9cbad647db"
data modify storage flow:main StoppedBy set value "stop"
say flow: stopped. It stays stopped until "function flow_admin:resume" runs.
