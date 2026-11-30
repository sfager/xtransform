<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:template match="/"><xsl:value-of select="number('1e3')"/>|<xsl:value-of select="number('+5')"/>|<xsl:value-of select="number('-0')"/>|<xsl:value-of select="string(-0)"/>|<xsl:value-of select="number('0x10')"/>|<xsl:value-of select="number(' -3.5 ')"/></xsl:template>
</xsl:stylesheet>
