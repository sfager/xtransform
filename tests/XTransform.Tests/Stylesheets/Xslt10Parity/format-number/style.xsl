<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:decimal-format name="eu" decimal-separator="," grouping-separator="."/>
<xsl:template match="/"><xsl:value-of select="format-number(1234567.891,'#,##0.00')"/>|<xsl:value-of select="format-number(0.5,'#%')"/>|<xsl:value-of select="format-number(-42,'#;(#)')"/>|<xsl:value-of select="format-number(1234.5,'#.###,00','eu')"/>|<xsl:value-of select="format-number(3.5,'0')"/>|<xsl:value-of select="format-number(1 div 0,'0')"/>|<xsl:value-of select="format-number(number('x'),'0')"/></xsl:template>
</xsl:stylesheet>
