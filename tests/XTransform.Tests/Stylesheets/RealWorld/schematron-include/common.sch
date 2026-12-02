<?xml version="1.0" encoding="UTF-8"?>
<iso:pattern xmlns:iso="http://purl.oclc.org/dsdl/schematron" id="ids">
  <iso:rule context="*[@id]">
    <iso:assert test="count(//*[@id = current()/@id]) = 1">The id <iso:value-of select="@id"/> is used more than once.</iso:assert>
  </iso:rule>
</iso:pattern>
