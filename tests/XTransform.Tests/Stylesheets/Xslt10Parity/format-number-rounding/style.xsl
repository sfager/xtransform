<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:template match="/"><xsl:value-of select="format-number(2.5,'0')"/>|<xsl:value-of select="format-number(3.5,'0')"/>|<xsl:value-of select="format-number(0.05,'0.0')"/>|<xsl:value-of select="format-number(0.25,'0.0')"/>|<xsl:value-of select="format-number(1.005,'0.00')"/></xsl:template>
</xsl:stylesheet>
