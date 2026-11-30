<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:template match="/"><xsl:value-of select="round(-0.4)"/>|<xsl:value-of select="1 div 0"/>|<xsl:value-of select="-1 div 0"/>|<xsl:value-of select="-0"/>|<xsl:value-of select="1000000 * 2"/>|<xsl:value-of select="1000000 * 1000000 * 1000000"/>|<xsl:value-of select="0.000001 * 1"/>|<xsl:value-of select="123456789.123456789"/>|<xsl:value-of select="sum(/descendant::*[false()]) + 12345678"/></xsl:template>
</xsl:stylesheet>
